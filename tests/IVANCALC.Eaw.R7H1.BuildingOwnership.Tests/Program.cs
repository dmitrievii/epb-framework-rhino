using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;

const EawTechnicalService H = EawTechnicalService.SpaceHeating;
const string Src = "TEST:R7H1";
var assertions = 0;
void Check(bool condition, string name)
{
    assertions++;
    if (!condition) throw new Exception("R7H1 FAIL: " + name);
    Console.WriteLine("PASS: " + name);
}
EawEnergyPort Port(string owner, string role, EawEnergyPortDirection dir) =>
    new(owner + "." + role, owner, dir, EawEnergyDomain.Thermal,
        dir == EawEnergyPortDirection.Output ? EawEnergyPortRole.UsefulService : EawEnergyPortRole.SourceEnergy,
        H, EawTransferMedium.Water, SourceId: Src);
EawEmissionSystem Em(string id) => new(id, "RADIATOR", H, EawEmissionSupplyMode.Circuit,
    new[] { Port(id, "IN", EawEnergyPortDirection.Input) }, Src);
EawDistributionCircuit Cct(string id, double supply, double ret) => new(id,"HYDRONIC",H,EawTransferMedium.Water,
    new[] {Port(id,"IN",EawEnergyPortDirection.Input),Port(id,"OUT",EawEnergyPortDirection.Output)},
    supply,ret,EawThermalQualityClass.HighTemperature,null,null,Src);
EawGeneratorUnit Gen(string id) => new(id,"BOILER",H,
    new[] {Port(id,"OUT",EawEnergyPortDirection.Output)},
    new[] {new EawGeneratorCapability(H,id+".OUT",1.0)},Src);
EawStorageUnit Sto(string id) => new(id,"BUFFER",H,
    new[] {Port(id,"IN",EawEnergyPortDirection.Input), Port(id,"OUT",EawEnergyPortDirection.Output)},
    200.0, Src);
EawSystemConnection Edge(string id,string from,string to) => new(id,from,to,H,Src);
EawZoneEmissionAssignment Assign(string zone,string emitter) => new(new ZoneId(zone),emitter,H,
    EawEmissionAllocationMode.FullService,1.0,null,Src);
EawTechnicalSystemModel Model(bool keepSecondZone = true, bool secondGen = false, bool dispatch = false,
    bool invalidCircuit = false, bool sharedEmitter = false, bool reusePhysicalId = false)
{
    var emitters = new[] {Em("E1"),Em("E2")};
    var circuits = new[] {Cct("C1",35,20),Cct("C2",invalidCircuit?20:75,55)};
    var gens = secondGen ? new[] {Gen("G1"),Gen("G2")} : new[] {Gen("G1")};
    if (reusePhysicalId) gens = new[] { Gen("C1") }; // identity collision in canonical source
    var plant = new EawPlant("P1","PLANT",H,gens.Select(x=>x.Id).ToArray(),new[] {"ST1"},
        new[] {"C1","C2"},dispatch?"DISPATCH1":null,Src);
    var policies = dispatch ? new[] {new EawDispatchPolicy("DISPATCH1",EawDispatchMode.BivalentParallel,
        Array.Empty<EawDispatchServicePriority>(), gens.Select((x,i)=>new EawGeneratorDispatchPriority(x.Id,H,i)).ToArray(),
        Array.Empty<EawDispatchConstraint>(), Src)} : Array.Empty<EawDispatchPolicy>();
    var assignments = keepSecondZone
        ? new[] {Assign("Z1","E1"),Assign("Z2",sharedEmitter?"E1":"E2")}
        : new[] {Assign("Z1","E1")};
    var source = reusePhysicalId ? "C1.OUT" : "G1.OUT";
    var edges = new[] {
        Edge("K1",source,"C1.IN"),Edge("K2",source,"C2.IN"),
        Edge("K3","C1.OUT","E1.IN"),Edge("K4","C2.OUT","E2.IN")
    };
    if (secondGen) edges = edges.Concat(new[] {Edge("K5","G2.OUT","C2.IN")}).ToArray();
    return new("R7H1-test",emitters,assignments,circuits,gens,new[] {Sto("ST1")},
        new[] {plant},edges,policies,Src);
}

var one = Model();
var view = EawBuildingOwnershipProjection.Resolve(EawTechnicalSystemTopologyResolver.Resolve(one));
Check(view.Circuits.Count == 2, "one building registry contains two independent circuits");
Check(view.BuildingEquipment.Count(x=>x.Kind=="Generator")==1, "shared generator remains one physical unit");
Check(view.BuildingEquipment.Single(x=>x.Kind=="Generator").ServedZoneIds.SequenceEqual(new[] {"Z1","Z2"}),
    "one building generator serves two zone pools without duplication");
Check(view.ZoneEmitters.Select(x=>x.EmissionId).OrderBy(x=>x).SequenceEqual(new[] {"E1","E2"}),
    "each zone owns only its emitter");
Check(view.Circuits.Single(x=>x.Id=="C1").DesignSupplyCelsius==35 &&
      view.Circuits.Single(x=>x.Id=="C2").DesignSupplyCelsius==75,
      "circuit 35/20 and 75/55 source temperatures are distinct, not per-zone copies");
Check(view.BuildingEquipment.Count(x=>x.Kind=="Storage")==1, "storage is registered once at building scope");
Check(!view.HasOwnershipConflicts, "valid building graph has no ownership conflicts");

var off = EawBuildingOwnershipProjection.Resolve(EawTechnicalSystemTopologyResolver.Resolve(Model(keepSecondZone:false)));
Check(off.ZoneEmitters.Count == 1, "zone without assigned emitter receives no fictitious zone service");
Check(off.BuildingEquipment.Count(x=>x.Kind=="Generator")==1 &&
      off.BuildingEquipment.Count(x=>x.Kind=="Storage")==1,
      "removing zone emitter does not remove building generator or storage");
var split = EawBuildingOwnershipProjection.Resolve(EawTechnicalSystemTopologyResolver.Resolve(Model(secondGen:true)));
Check(split.BuildingEquipment.Count(x=>x.Kind=="Generator")==2, "two generators preserve independent physical identities");
Check(split.Findings.Any(x=>x.Code=="EAW-R7H-DISPATCH-010"),
    "multi-generator plant without explicit bivalence policy is diagnosed");
var bivalent = EawBuildingOwnershipProjection.Resolve(EawTechnicalSystemTopologyResolver.Resolve(Model(secondGen:true,dispatch:true)));
Check(!bivalent.Findings.Any(x=>x.Code=="EAW-R7H-DISPATCH-010"),
    "explicit plant bivalence dispatch resolves authoring warning");
var repeated = EawBuildingOwnershipProjection.Resolve(EawTechnicalSystemTopologyResolver.Resolve(Model(sharedEmitter:true)));
Check(repeated.Findings.Any(x=>x.Code=="EAW-R7H-OWN-002"&&x.IsError),
    "one physical space-heating emitter cannot be owned by two zones");
var crossrole = EawBuildingOwnershipProjection.Resolve(EawTechnicalSystemTopologyResolver.Resolve(Model(reusePhysicalId:true)));
Check(crossrole.Findings.Any(x=>x.Code=="EAW-R7H-OWN-001"&&x.IsError),
    "generator ID colliding with circuit ID fails ownership validation");
var invalid = EawBuildingOwnershipProjection.Resolve(EawTechnicalSystemTopologyResolver.Resolve(Model(invalidCircuit:true)));
Check(invalid.Findings.Any(x=>x.Code=="EAW-R7H-TEMP-010"&&x.IsError),
    "infeasible heating design supply/return direction is diagnosed");
// HF1: same-kind duplicate IDs must remain diagnostic, not terminate validation.
var duplicateEmitter = Model() with { Emissions = new[]{Em("E1"), Em("E1"), Em("E2")} };
var duplicateEmitterResolution = EawTechnicalSystemTopologyResolver.Resolve(duplicateEmitter);
Check(!duplicateEmitterResolution.IsTopologicallyResolved &&
      duplicateEmitterResolution.StructuralValidation.Findings.Any(x=>x.Code=="EAW-TS-010"&&x.IsError),
    "same-kind duplicate emitter fails closed without an exception");
var duplicateCircuit = Model() with { Circuits = new[]{Cct("C1",35,20),Cct("C1",35,20),Cct("C2",75,55)} };
var duplicateCircuitResolution = EawTechnicalSystemTopologyResolver.Resolve(duplicateCircuit);
Check(!duplicateCircuitResolution.IsTopologicallyResolved &&
      duplicateCircuitResolution.StructuralValidation.Findings.Any(x=>x.Code=="EAW-TS-011"&&x.IsError),
    "same-kind duplicate circuit fails closed without an exception");
Console.WriteLine($"R7H1 building graph checks PASS: {assertions}");
