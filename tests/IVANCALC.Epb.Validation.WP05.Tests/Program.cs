using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Eaw.BuildingIntegration;
using System.Text.Json;
using N = IVANCALC.Epb.Iso52016.Iso52016SharedInterzoneNetwork;

var checks = 0; var failures = 0;
var evidence = new List<object>();
void Verify(bool condition,string label,string? detail=null)
{
    checks++;if(!condition)failures++;
    Console.WriteLine($"{(condition?"PASS":"FAIL")} {label} {detail}");
    evidence.Add(new {test=label,pass=condition,detail});
}
const double area=30,capacity=120000,cAir=200000, dt=3600;
N.Zone[] Zones(int n)=>Enumerable.Range(0,n).Select(i=>new N.Zone("Z"+(i+1),cAir)).ToArray();
N.Wall W(string id,string a,string b,double c=capacity,double r=1.5)
    => new(id,a,b,area,r,c,Iso52016MassDistributionClass.D);
N.Hour[] Hours(int count,Func<int,N.Hour> generate)=>Enumerable.Range(0,count).Select(generate).ToArray();
N.Hour Hour(double qA=0,double qB=0,double qC=0)
    => new(dt,new Dictionary<string,double>{{"Z1",qA}},qC==0
        ? new Dictionary<string,double>{{"Z2",qB}}
        : new Dictionary<string,double>{{"Z2",qB},{"Z3",qC}});
static double MaxResidual(N.Result r)=>r.Hours.Max(h=>Math.Abs(h.CumulativeEnergyBalanceResidualJoules));
static double MaxHourResidual(N.Result r)=>r.Hours.Max(h=>Math.Abs(h.HourEnergyBalanceResidualJoules));
var two=N.Calculate(Zones(2),new[]{W("W12","Z1","Z2")},Hours(144,i=>Hour(i<8?1200:0)));
Verify(Math.Abs(two.PhysicalWallHeatCapacityJoulesPerKelvin-area*capacity)<1e-6,"Physical wall counted once",$"C={two.PhysicalWallHeatCapacityJoulesPerKelvin:R}");
Verify(MaxResidual(two)<1e-3,"Two-zone cumulative first law",$"maxResidualJ={MaxResidual(two):R}");
Verify(MaxHourResidual(two)<1e-3,"Two-zone per-hour first law",$"maxHourlyResidualJ={MaxHourResidual(two):R}");
Verify(two.Hours[^1].State.AirTemperatureCelsius["Z2"]>20,"Z2 responds to heated Z1",$"Tz2={two.Hours[^1].State.AirTemperatureCelsius["Z2"]:R}");
Verify(two.Hours[^1].State.WallNodeTemperatureCelsius["W12"].Count==5,"Single shared 5-node solid state");
Verify(two.Hours[0].State.WallNodeTemperatureCelsius["W12"][0]!=two.Hours[0].State.WallNodeTemperatureCelsius["W12"][4],"Room-facing wall surface temperatures differ physically");
var three=N.Calculate(Zones(3),new[]{W("W12","Z1","Z2"),W("W23","Z2","Z3")},Hours(144,i=>Hour(i<8?1200:0)));
Verify(Math.Abs(three.PhysicalWallHeatCapacityJoulesPerKelvin-2*area*capacity)<1e-6,"Three-zone two physical wall inventories counted once");
Verify(MaxResidual(three)<1e-3,"Three-zone cumulative first law",$"maxResidualJ={MaxResidual(three):R}");
Verify(MaxHourResidual(three)<1e-3,"Three-zone per-hour first law",$"maxHourlyResidualJ={MaxHourResidual(three):R}");
Verify(three.Hours[^1].State.AirTemperatureCelsius["Z3"]>20,"Three-zone heat reaches zone Z3");
Verify(three.Hours[^1].MeanRadiantTemperatureCelsius["Z2"]>20,"Middle-zone MRT from shared wall surfaces");
var mixed=N.Calculate(Zones(3),new[]{W("W12","Z1","Z2"),W("W23","Z2","Z3")},Hours(48,_=>Hour(0,1000,-800)));
Verify(MaxResidual(mixed)<1e-3,"Simultaneous heat/cool cumulative first law",$"maxResidualJ={MaxResidual(mixed):R}");
Verify(MaxHourResidual(mixed)<1e-3,"Simultaneous heat/cool per-hour first law",$"maxHourlyResidualJ={MaxHourResidual(mixed):R}");
Verify(mixed.Hours[^1].State.AirTemperatureCelsius["Z2"]>19,"Third zone receives cross-zone thermal effects");
var light=N.Calculate(Zones(2),new[]{W("W12","Z1","Z2",12800,1.5)},Hours(144,i=>Hour(i<8?1200:0)));
var heavy=N.Calculate(Zones(2),new[]{W("W12","Z1","Z2",324000,1.5)},Hours(144,i=>Hour(i<8?1200:0)));
Verify(Math.Abs(light.Hours[24].State.AirTemperatureCelsius["Z2"]-heavy.Hours[24].State.AirTemperatureCelsius["Z2"])>1e-4,"Same R, different C causes different transient");
Verify(MaxResidual(light)<1e-3 && MaxResidual(heavy)<1e-3,"Light and heavy wall energy closures");
var reverse=N.Calculate(Zones(2),new[]{W("W12","Z2","Z1")},Hours(144,i=>Hour(i<8?1200:0)));
Verify(Math.Abs(reverse.Hours[^1].State.AirTemperatureCelsius["Z1"]-two.Hours[^1].State.AirTemperatureCelsius["Z1"])<1e-9,"Pair orientation invariant (symmetric physical wall)");
var staticModel=N.Calculate(Zones(2),new[]{W("W12","Z1","Z2")},Hours(24,_=>Hour()));
Verify(staticModel.Hours.All(x=>Math.Abs(x.State.AirTemperatureCelsius["Z1"]-20)<1e-10),"Adiabatic equilibrium no fictitious energy");
Verify(MaxResidual(staticModel)<1e-3,"Adiabatic zero-gain conservation");
var rejected=0;
void Reject(Action x){try{x();}catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or NotSupportedException){rejected++;}}
Reject(()=>N.Calculate(Zones(2),new[]{W("W12","Z1","Z2"),W("W12","Z1","Z2")},Hours(1,_=>Hour())));
Reject(()=>N.Calculate(Zones(2),new[]{W("W12","Z1","Z1")},Hours(1,_=>Hour())));
Reject(()=>N.Calculate(Zones(2),new[]{W("W12","Z1","Z2",-1)},Hours(1,_=>Hour())));
Reject(()=>N.Calculate(Zones(2),new[]{W("W12","Z1","Z2",120000,0)},Hours(1,_=>Hour())));
Reject(()=>N.Calculate(Zones(2),new[]{W("W12","Z1","Z2")},Hours(1,_=>new N.Hour(dt,new Dictionary<string,double>{{"BAD",100}},new Dictionary<string,double>()))));
Reject(()=>N.Calculate(Zones(2),new[]{W("W12","Z1","Z2")},Hours(1,_=>new N.Hour(dt,new Dictionary<string,double>{{"Z1",double.NaN}},new Dictionary<string,double>()))));
Verify(rejected==6,"Invalid topology and nonphysical inputs fail closed",$"rejections={rejected}");
// Additional independent topology, distribution and asymmetric-surface checks.
foreach(var massClass in Enum.GetValues<Iso52016MassDistributionClass>())
{
    var result=N.Calculate(Zones(2),new[]{W("W12","Z1","Z2") with {MassDistribution=massClass}},Hours(48,i=>Hour(i<4?1200:0)));
    Verify(Math.Abs(result.PhysicalWallHeatCapacityJoulesPerKelvin-area*capacity)<1e-6,
        "Wall mass inventory for distribution "+massClass);
    Verify(MaxResidual(result)<1e-3,"Energy closure for distribution "+massClass);
}
var asymmetric=N.Calculate(Zones(3),new[]{
    W("W12","Z1","Z2") with {ConvectiveCoefficientA=3.1,ConvectiveCoefficientB=5.7,RadiativeCoefficientB=6.4},
    W("W23","Z2","Z3") with {ConvectiveCoefficientA=3.8,ConvectiveCoefficientB=4.4,RadiativeCoefficientA=2.1}
},Hours(72,i=>Hour(i<10?850:0)));
Verify(MaxResidual(asymmetric)<1e-3,"Asymmetric surface coefficients conserve global energy");
// Different initial air/surface temperatures are a physically valid nonuniform state.
var unequalInitial=new N.State(
    new Dictionary<string,double>{{"Z1",25},{"Z2",17}},
    new Dictionary<string,IReadOnlyList<double>>{{"W12",new[]{24d,23d,22d,21d,20d}}});
var initialRun=N.Calculate(Zones(2),new[]{W("W12","Z1","Z2")},Hours(48,_=>Hour()),InitialState:unequalInitial);
Verify(MaxResidual(initialRun)<1e-3,"Nonuniform initial state conserved without HVAC");

// Exercise the REAL Eaw Annex-D physical PairId -> shared single-wall inventory adapter.
var pairSource=Iso52016Standard.Source("Annex D");
Iso52016HourlySolverInput SourceZone(string id,string boundaryId,double arealC=capacity,double wallArea=area,
    Iso52016MassDistributionClass kind=Iso52016MassDistributionClass.D)
{
    var iz="IZ:"+boundaryId;
    var wall=new Iso52016ElementInput(iz,Iso52016ElementKind.OpaqueInterzone,wallArea,1.5,null,arealC,kind,
        0,0,4,4,4,4,0,"INTERZONE");
    var boundary=new Iso52016HourlyBoundaryInput(new[]{dt},new[]{0d},new[]{0d},new[]{0d},new[]{0d},
        new[]{-100d},new[]{100d},new Dictionary<string,IReadOnlyList<double>>(),new[]{1},
        new Dictionary<string,IReadOnlyList<double>>{{iz,new[]{20d}}});
    return new(new Iso52016ZoneInput(id,100,cAir,0,.4,.1,.4,.4,0,0,0),new[]{wall},boundary,0,1,20,pairSource);
}
var canonicalPair=new EawInterzoneCoupling("PHY-W12","Z1","Z2",new[]{"IZ-A"},new[]{"IZ-B"},20,
    0,0,0,0,"PreviousHourAdjacentSurfaceNode","NO_EXPLICIT_INTERZONE_AIRFLOW",pairSource,Array.Empty<string>());
var physicalInputs=new Dictionary<string,Iso52016HourlySolverInput> {
    ["Z1"]=SourceZone("Z1","IZ-A"),["Z2"]=SourceZone("Z2","IZ-B")};
var mapped=EawIso52016SharedInterzoneMapper.Build(new[]{canonicalPair},physicalInputs);
Verify(mapped.Count==1 && mapped[0].PhysicalWallId=="PHY-W12","Real materializer PairId maps to one physical wall");
Verify(Math.Abs(mapped[0].ArealHeatCapacityJoulesPerSquareMetreKelvin-capacity)<1e-9,
    "Real Eaw adapter preserves physical construction areal capacity exactly once");
var mappedSolution=N.Calculate(Zones(2),mapped,Hours(144,i=>Hour(i<8?1200:0)));
Verify(MaxResidual(mappedSolution)<1e-3,"Eaw PairId -> shared-wall kernel conserves energy");
var mismatchInputs=new Dictionary<string,Iso52016HourlySolverInput>(physicalInputs) {
    ["Z2"]=SourceZone("Z2","IZ-B",capacity+1000)};
Reject(()=>EawIso52016SharedInterzoneMapper.Build(new[]{canonicalPair},mismatchInputs));
var asymmetricPair=canonicalPair with {BoundaryIdsA=new[]{"IZ-A","IZ-C"}};
Reject(()=>EawIso52016SharedInterzoneMapper.Build(new[]{asymmetricPair},physicalInputs));
var missingFace=canonicalPair with {BoundaryIdsB=new[]{"MISSING"}};
Reject(()=>EawIso52016SharedInterzoneMapper.Build(new[]{missingFace},physicalInputs));
Verify(rejected==9,"Real Eaw adapter rejects mismatched, multiface and missing mirrored partitions");
// WP05 R2: source-backed asymmetric layer discretization; single physical wall C.
var layeredConcreteWool=Iso52016LayeredWallDiscretization.FromLayers(new[] {
    new Iso52016PhysicalWallLayer("CONCRETE",.20,1.7,2300,900,8),
    new Iso52016PhysicalWallLayer("MINERAL_WOOL",.05,.04,45,840,4)
});
Verify(Math.Abs(layeredConcreteWool.ArealHeatCapacityJoulesPerSquareMetreKelvin-415890)<1e-6,
    "R2 full physical mass: 0.2*2300*900 + 0.05*45*840 counted once");
Verify(Math.Abs(layeredConcreteWool.ComponentResistanceSquareMetreKelvinPerWatt-(.2/1.7+.05/.04))<1e-12,
    "R2 physical series layer resistances from exact thickness and conductivity");
Verify(layeredConcreteWool.NodeArealCapacitiesJoulesPerSquareMetreKelvin.Count==14,
    "R2 layered thermal nodes retain 8 concrete and 4 mineral-wool cells plus two surfaces");
var newWall=W("W12","Z1","Z2",layeredConcreteWool.ArealHeatCapacityJoulesPerSquareMetreKelvin,
        layeredConcreteWool.ComponentResistanceSquareMetreKelvinPerWatt) with {
    MassDistribution=Iso52016MassDistributionClass.I,
    LayeredDiscretization=layeredConcreteWool};
var bothHeated=N.Calculate(Zones(2),new[]{newWall},Hours(24,i=>Hour(1200,1200)),InitialTemperatureCelsius:18);
var h0=bothHeated.Hours[0].State.WallNodeTemperatureCelsius["W12"];
Verify(h0[^1]>h0[0]+0.5,"R2 mineral-wool-facing surface warms faster than exposed concrete on both-side heating",
    $"concrete={h0[0]:R};wool={h0[^1]:R}");
Verify(MaxResidual(bothHeated)<1e-3,"R2 24h layer-resolved network first law",$"residualJ={MaxResidual(bothHeated):R}");
Verify(Math.Abs(bothHeated.PhysicalWallHeatCapacityJoulesPerKelvin-area*415890)<1e-5,
    "R2 no double storage for two zones facing same material stack");
var reversedLayers=Iso52016LayeredWallDiscretization.FromLayers(new []{
    new Iso52016PhysicalWallLayer("MINERAL_WOOL",.05,.04,45,840,4),
    new Iso52016PhysicalWallLayer("CONCRETE",.20,1.7,2300,900,8)
});
var reversedWall=newWall with{LayeredDiscretization=reversedLayers,ZoneA="Z2",ZoneB="Z1",MassDistribution=Iso52016MassDistributionClass.E};
var reversedBoth=N.Calculate(Zones(2),new[]{reversedWall},Hours(24,i=>Hour(1200,1200)),InitialTemperatureCelsius:18);
Verify(Math.Abs(reversedBoth.Hours[0].State.WallNodeTemperatureCelsius["W12"][0]-h0[^1])<1e-9,
    "R2 reversing physical orientation swaps wool and concrete surface temperatures exactly");
Verify(MaxResidual(reversedBoth)<1e-3,"R2 reversed orientation conserves energy");
Reject(()=>N.Calculate(Zones(2),new[]{newWall with{ArealHeatCapacityJoulesPerSquareMetreKelvin=415890*2}},
    Hours(1,_=>Hour())));
Reject(()=>N.Calculate(Zones(2),new[]{newWall with{ComponentThermalResistanceSquareMetreKelvinPerWatt=0.3}},
    Hours(1,_=>Hour())));
Verify(rejected==11,"R2 reject double mass and false combined layer resistance");
// R2 actual EAW PairId contract with explicit A-to-B layer ownership and mirrored I/E classes.
var concreteSide=SourceZone("Z1","IZ-A",layeredConcreteWool.ArealHeatCapacityJoulesPerSquareMetreKelvin);
var woolSide=SourceZone("Z2","IZ-B",layeredConcreteWool.ArealHeatCapacityJoulesPerSquareMetreKelvin);
concreteSide=concreteSide with{Elements=new[]{concreteSide.Elements[0] with{
    ComponentThermalResistanceSquareMetreKelvinPerWatt=layeredConcreteWool.ComponentResistanceSquareMetreKelvinPerWatt,
    MassDistributionClass=Iso52016MassDistributionClass.I}}};
woolSide=woolSide with{Elements=new[]{woolSide.Elements[0] with{
    ComponentThermalResistanceSquareMetreKelvinPerWatt=layeredConcreteWool.ComponentResistanceSquareMetreKelvinPerWatt,
    MassDistributionClass=Iso52016MassDistributionClass.E}}};
var physicalSourcePair=new Dictionary<string,Iso52016HourlySolverInput>{{"Z1",concreteSide},{"Z2",woolSide}};
var authoredLayers=new Dictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>{
    ["PHY-W12"]=new("PHY-W12",layeredConcreteWool.LayersZoneAToZoneB,"MODEL:TEST_CONCRETE_WOOL_A_TO_B")};
var nativeLayered=EawIso52016SharedInterzoneMapper.BuildLayered(new[]{canonicalPair},physicalSourcePair,authoredLayers);
Verify(nativeLayered[0].MassDistribution==Iso52016MassDistributionClass.E,
    "R2 zone-A interior Class I must map to global pl1 mass (Class E), not inverted pl5");
Verify(nativeLayered.Count==1 && nativeLayered[0].LayeredDiscretization is not null,
    "R2 typed EAW materializer PairId maps to ONE layer-resolved physical shared wall");
Verify(Math.Abs(nativeLayered[0].LayeredDiscretization!.ArealHeatCapacityJoulesPerSquareMetreKelvin-415890)<1e-6,
    "R2 mass from actual mirrored EAW two-face inputs is exactly one layer stack");
Reject(()=>EawIso52016SharedInterzoneMapper.BuildLayered(new[]{canonicalPair},physicalSourcePair,
    new Dictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>()));
Reject(()=>EawIso52016SharedInterzoneMapper.BuildLayered(new[]{canonicalPair},physicalSourcePair,
    new Dictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>{
        ["PHY-W12"]=new("PHY-W12",layeredConcreteWool.LayersZoneAToZoneB,"UNQUALIFIED")}));
Verify(rejected==13,"R2 missing layered direction and provenance fail closed");
// Actual EPB Construction contract: preserve authored layer ordering and both dynamic properties.
var constructionSource=new EpbSourceReference("WP05R2_MATERIAL_TEST","1",
    EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
EpbMaterialLayer AuthoredLayer(string id,double thickness,double lambda,double density,double cp)
    => new(id,id,thickness,new EpbMaterialThermalProperty(lambda,null,constructionSource),constructionSource)
    {DynamicProperty=new EpbMaterialDynamicProperty(density,cp,constructionSource)};
var authoredConstruction=new EpbOpaqueConstruction("WALL-CW","Concrete + mineral wool",
    new IEpbConstructionLayer[]{AuthoredLayer("CONCRETE",.20,1.70,2300,900),
        AuthoredLayer("MINERAL_WOOL",.05,.040,45,840)},constructionSource);
var ownedForward=EawIso52016SharedInterzoneMapper.PhysicalLayersFromConstruction(authoredConstruction,true);
var ownedReverse=EawIso52016SharedInterzoneMapper.PhysicalLayersFromConstruction(authoredConstruction,false);
Verify(ownedForward[0].MaterialId=="CONCRETE"&&ownedForward[^1].MaterialId=="MINERAL_WOOL",
    "R2 EPB Construction A-to-B order preserved with authored material properties");
Verify(ownedReverse[0].MaterialId=="MINERAL_WOOL"&&ownedReverse[^1].MaterialId=="CONCRETE",
    "R2 EPB Construction reversed face order is explicitly inverted");
Verify(Math.Abs(Iso52016LayeredWallDiscretization.FromLayers(ownedForward).ArealHeatCapacityJoulesPerSquareMetreKelvin-415890)<1e-6,
    "R2 EPB authored materials yield one physical wall capacity");
var missingDynamics=new EpbOpaqueConstruction("WALL-NODATA","No rho c",
    new IEpbConstructionLayer[]{new EpbMaterialLayer("W","W",.05,
        new EpbMaterialThermalProperty(.04,null,constructionSource),constructionSource)},constructionSource);
Reject(()=>EawIso52016SharedInterzoneMapper.PhysicalLayersFromConstruction(missingDynamics,true));
Verify(rejected==14,"R2 missing dynamic material heat capacity rejected rather than defaulted");
// Independent physically anchored 5-minute equal-air-step transient: Tair A=B=24 C, wall initially 18 C.
var wall5min=newWall with{ConvectiveCoefficientA=8d,ConvectiveCoefficientB=8d,
    RadiativeCoefficientA=0d,RadiativeCoefficientB=0d};
var fixedAirHours=Enumerable.Range(0,24).Select(_=>new N.Hour(300d,
    new Dictionary<string,double>(),new Dictionary<string,double>()) {
    PrescribedAirTemperatureCelsius=new Dictionary<string,double>{{"Z1",24d},{"Z2",24d}}
}).ToArray();
var dirichlet=N.Calculate(Zones(2),new[]{wall5min},fixedAirHours,InitialTemperatureCelsius:18);
var fixed5=dirichlet.Hours[0].State.WallNodeTemperatureCelsius["W12"];
Verify(Math.Abs(fixed5[0]-18.51767522631527)<0.0001,
    "R2 first 5min concrete surface matches independently computed 1D finite-volume reference",$"T={fixed5[0]:R}");
Verify(Math.Abs(fixed5[^1]-22.736100637433147)<0.0001,
    "R2 first 5min mineral-wool surface matches independent 1D numerical reference",$"T={fixed5[^1]:R}");
Verify(MaxResidual(dirichlet)<1e-3,"R2 2-hour thermostat-controlled transient conservative first law",
    $"maxResidualJ={MaxResidual(dirichlet):R}");
Verify(dirichlet.Hours.All(h=>Math.Abs(h.State.AirTemperatureCelsius["Z1"]-24)<1e-10 &&
    Math.Abs(h.State.AirTemperatureCelsius["Z2"]-24)<1e-10),
    "R2 two zones maintain same prescribed air temperature without wall surface equality");
Verify(dirichlet.Hours.All(h=>h.PrescribedTemperatureHvacWatts?.Count==2),
    "R2 ideal heating to maintain equal air temperatures is reconstructed from air-node first law");
var outPath=Environment.GetEnvironmentVariable("WP05_EVIDENCE_JSON");
if(!string.IsNullOrEmpty(outPath))File.WriteAllText(outPath,JsonSerializer.Serialize(new{checks,failures,evidence,scenarios=new{
 twoZone=new{hours=two.Hours.Count,maxResidualJ=MaxResidual(two),lastResidualJ=two.LastEnergyBalanceResidualJoules,initialJ=two.InitialStoredEnergyJoules,lastJ=two.Hours[^1].PhysicalStoredEnergyJoules,inputsJ=two.Hours[^1].TotalExternalAndGeneratedEnergyJoules},
 threeZone=new{maxResidualJ=MaxResidual(three),lastResidualJ=three.LastEnergyBalanceResidualJoules},
 mixedHvac=new{maxResidualJ=MaxResidual(mixed),lastResidualJ=mixed.LastEnergyBalanceResidualJoules}},
 trace2=two.Hours.Select((h,i)=>new {hour=i+1,air=h.State.AirTemperatureCelsius,wall=h.State.WallNodeTemperatureCelsius["W12"],
    inputWatts=i<8?1200d:0d,storedJ=h.PhysicalStoredEnergyJoules,residualJ=h.CumulativeEnergyBalanceResidualJoules}),
 trace3=three.Hours.Select((h,i)=>new {hour=i+1,air=h.State.AirTemperatureCelsius,
    wall12=h.State.WallNodeTemperatureCelsius["W12"],wall23=h.State.WallNodeTemperatureCelsius["W23"],
    inputWatts=i<8?1200d:0d,storedJ=h.PhysicalStoredEnergyJoules,residualJ=h.CumulativeEnergyBalanceResidualJoules}),
 traceHvac=mixed.Hours.Select((h,i)=>new {hour=i+1,air=h.State.AirTemperatureCelsius,
    wall12=h.State.WallNodeTemperatureCelsius["W12"],wall23=h.State.WallNodeTemperatureCelsius["W23"],
    deliveredWatts=200d,storedJ=h.PhysicalStoredEnergyJoules,residualJ=h.CumulativeEnergyBalanceResidualJoules})
},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"WP05_GATE: checks={checks} failures={failures}");
return failures==0?0:1;
