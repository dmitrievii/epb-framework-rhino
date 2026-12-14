using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

var failures = new List<string>();
var checks = 0;
void Check(bool ok, string name, string detail = "")
{
    checks++;
    if (ok) Console.WriteLine($"PASS {name}");
    else failures.Add($"FAIL {name}: {detail}");
}

const string Src = "TEST:7.23.2";
EawEnergyPort Port(string id, string owner, EawEnergyPortDirection dir, EawTechnicalService service, EawTransferMedium medium = EawTransferMedium.Water) =>
    new(id, owner, dir, EawEnergyDomain.Thermal,
        dir == EawEnergyPortDirection.Input ? EawEnergyPortRole.SourceEnergy : EawEnergyPortRole.UsefulService,
        service, medium, "THERMAL", SourceId: Src);

EawEmissionSystem Emission(string id, EawTechnicalService service, EawEmissionSupplyMode mode = EawEmissionSupplyMode.Circuit, EawTransferMedium medium = EawTransferMedium.Water) =>
    new(id, "TEST.EMISSION", service, mode,
        new[] { new EawEnergyPort($"{id}.IN", id, EawEnergyPortDirection.Input, EawEnergyDomain.Thermal, EawEnergyPortRole.UsefulService, service, medium, "THERMAL", SourceId: Src) }, Src);

EawDistributionCircuit Circuit(string id, EawTechnicalService service, EawTransferMedium medium = EawTransferMedium.Water) =>
    new(id, "TEST.CIRCUIT", service, medium,
        new[] { Port($"{id}.IN", id, EawEnergyPortDirection.Input, service, medium), Port($"{id}.OUT", id, EawEnergyPortDirection.Output, service, medium) },
        service == EawTechnicalService.SpaceHeating ? 40 : 14,
        service == EawTechnicalService.SpaceHeating ? 30 : 18,
        service == EawTechnicalService.SpaceHeating ? EawThermalQualityClass.LowTemperature : EawThermalQualityClass.ChilledHighTemperature,
        null, null, Src);

EawGeneratorUnit Generator(string id, EawTechnicalService service, EawTransferMedium medium = EawTransferMedium.Water) =>
    new(id, "TEST.GENERATOR", service,
        new[] { Port($"{id}.OUT", id, EawEnergyPortDirection.Output, service, medium) },
        new[] { new EawGeneratorCapability(service, $"{id}.OUT", 50) }, Src);

EawPlant Plant(string id, EawTechnicalService service, IEnumerable<string> generators, IEnumerable<string> circuits, string? dispatch = null) =>
    new(id, "TEST.PLANT", service, generators.ToArray(), Array.Empty<string>(), circuits.ToArray(), dispatch, Src);

EawSystemConnection Con(string id, string from, string to, EawTechnicalService service) => new(id, from, to, service, Src);

EawTechnicalSystemModel Model(
    IEnumerable<EawEmissionSystem> emissions,
    IEnumerable<EawZoneEmissionAssignment> assignments,
    IEnumerable<EawDistributionCircuit> circuits,
    IEnumerable<EawGeneratorUnit> generators,
    IEnumerable<EawPlant> plants,
    IEnumerable<EawSystemConnection> connections,
    IEnumerable<EawDispatchPolicy>? dispatches = null,
    IEnumerable<EawStorageUnit>? storages = null) =>
    new("7.23.2-test", emissions.ToArray(), assignments.ToArray(), circuits.ToArray(), generators.ToArray(), (storages ?? Array.Empty<EawStorageUnit>()).ToArray(), plants.ToArray(), connections.ToArray(), (dispatches ?? Array.Empty<EawDispatchPolicy>()).ToArray(), Src);

// 1) Normal hydronic path resolves Zone -> Emission -> Circuit -> Plant -> Generator.
var z1 = new ZoneId("Z1");
var m1 = Model(
    new[] { Emission("E1", EawTechnicalService.SpaceHeating) },
    new[] { new EawZoneEmissionAssignment(z1, "E1", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, Src) },
    new[] { Circuit("C1", EawTechnicalService.SpaceHeating) },
    new[] { Generator("G1", EawTechnicalService.SpaceHeating) },
    new[] { Plant("P1", EawTechnicalService.SpaceHeating, new[] { "G1" }, new[] { "C1" }) },
    new[] { Con("K1", "G1.OUT", "C1.IN", EawTechnicalService.SpaceHeating), Con("K2", "C1.OUT", "E1.IN", EawTechnicalService.SpaceHeating) });
var r1 = EawTechnicalSystemTopologyResolver.Resolve(m1);
Check(r1.StructuralValidation.IsValid, "hydronic structural validation");
Check(r1.IsCalculationReady, "hydronic path calculation ready", string.Join(" | ", r1.Findings.Select(x => x.Message)));
Check(r1.Paths.Single().State == EawResolvedPathState.Complete, "hydronic path complete");
Check(r1.Paths.Single().CircuitIds.SequenceEqual(new[] { "C1" }), "hydronic path owns circuit");
Check(r1.Paths.Single().GeneratorUnitIds.SequenceEqual(new[] { "G1" }), "hydronic path reaches generator");
Check(r1.Paths.Single().PlantIds.SequenceEqual(new[] { "P1" }), "hydronic path resolves Plant ownership");
Check(r1.IsHeated(z1) && !r1.IsCooled(z1), "conditioning derives from emission assignment");

// 2) Direct-local electric path is complete without fabricating a distribution circuit.
var zd = new ZoneId("ZD");
var directEmission = Emission("ED", EawTechnicalService.SpaceHeating, EawEmissionSupplyMode.DirectLocal, EawTransferMedium.DirectLocal);
var directGen = Generator("GD", EawTechnicalService.SpaceHeating, EawTransferMedium.DirectLocal);
var md = Model(
    new[] { directEmission },
    new[] { new EawZoneEmissionAssignment(zd, "ED", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, Src) },
    Array.Empty<EawDistributionCircuit>(), new[] { directGen },
    new[] { Plant("PD", EawTechnicalService.SpaceHeating, new[] { "GD" }, Array.Empty<string>()) },
    new[] { Con("KD", "GD.OUT", "ED.IN", EawTechnicalService.SpaceHeating) });
var rd = EawTechnicalSystemTopologyResolver.Resolve(md);
Check(rd.IsCalculationReady, "direct-local path calculation ready");
Check(rd.Paths.Single().CircuitIds.Count == 0, "direct-local path has no fake circuit");
Check(rd.Paths.Single().PlantIds.SequenceEqual(new[] { "PD" }), "direct-local generator resolves Plant ownership");

// 3) One explicit shared Plant can serve multiple zones/circuits without being duplicated or guessed.
var za = new ZoneId("ZA");
var zb = new ZoneId("ZB");
var shared = Model(
    new[] { Emission("EA", EawTechnicalService.SpaceHeating), Emission("EB", EawTechnicalService.SpaceHeating) },
    new[]
    {
        new EawZoneEmissionAssignment(za, "EA", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, Src),
        new EawZoneEmissionAssignment(zb, "EB", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, Src),
    },
    new[] { Circuit("CA", EawTechnicalService.SpaceHeating), Circuit("CB", EawTechnicalService.SpaceHeating) },
    new[] { Generator("GS", EawTechnicalService.SpaceHeating) },
    new[] { Plant("PS", EawTechnicalService.SpaceHeating, new[] { "GS" }, new[] { "CA", "CB" }) },
    new[]
    {
        Con("KGA", "GS.OUT", "CA.IN", EawTechnicalService.SpaceHeating), Con("KGB", "GS.OUT", "CB.IN", EawTechnicalService.SpaceHeating),
        Con("KEA", "CA.OUT", "EA.IN", EawTechnicalService.SpaceHeating), Con("KEB", "CB.OUT", "EB.IN", EawTechnicalService.SpaceHeating),
    });
var rs = EawTechnicalSystemTopologyResolver.Resolve(shared);
Check(rs.IsCalculationReady && rs.Paths.Count == 2, "shared Plant resolves both zone branches");
Check(rs.Plants.Single().IsSharedAcrossZones, "shared Plant scope explicitly reports multiple zones");
Check(rs.Plants.Single().ZoneIds.Select(x => x.Value).SequenceEqual(new[] { "ZA", "ZB" }), "shared Plant zone ownership deterministic");

// 4) Two emitters in one zone remain two independent branches; resolver never collapses them.
var zm = new ZoneId("ZM");
var multiEmission = Model(
    new[] { Emission("EM1", EawTechnicalService.SpaceHeating), Emission("EM2", EawTechnicalService.SpaceHeating) },
    new[]
    {
        new EawZoneEmissionAssignment(zm, "EM1", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.Fraction, 0.6, null, Src),
        new EawZoneEmissionAssignment(zm, "EM2", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.Fraction, 0.4, null, Src),
    },
    new[] { Circuit("CM", EawTechnicalService.SpaceHeating) },
    new[] { Generator("GM", EawTechnicalService.SpaceHeating) },
    new[] { Plant("PM", EawTechnicalService.SpaceHeating, new[] { "GM" }, new[] { "CM" }) },
    new[]
    {
        Con("KGM", "GM.OUT", "CM.IN", EawTechnicalService.SpaceHeating),
        Con("KM1", "CM.OUT", "EM1.IN", EawTechnicalService.SpaceHeating), Con("KM2", "CM.OUT", "EM2.IN", EawTechnicalService.SpaceHeating),
    });
var rm = EawTechnicalSystemTopologyResolver.Resolve(multiEmission);
Check(rm.IsCalculationReady && rm.Paths.Count == 2, "multiple emission branches preserved");
Check(rm.Paths.All(x => x.PlantIds.SequenceEqual(new[] { "PM" })), "multiple emissions resolve same Plant without collapse");

// 5) A physical node claimed by multiple Plants is ambiguous and fails closed.
var amb = Model(
    new[] { Emission("EAMB", EawTechnicalService.SpaceHeating) },
    new[] { new EawZoneEmissionAssignment(new ZoneId("ZAMB"), "EAMB", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, Src) },
    new[] { Circuit("CAMB", EawTechnicalService.SpaceHeating) },
    new[] { Generator("GAMB", EawTechnicalService.SpaceHeating) },
    new[]
    {
        Plant("PA", EawTechnicalService.SpaceHeating, new[] { "GAMB" }, new[] { "CAMB" }),
        Plant("PB", EawTechnicalService.SpaceHeating, new[] { "GAMB" }, new[] { "CAMB" }),
    },
    new[] { Con("KAMB1", "GAMB.OUT", "CAMB.IN", EawTechnicalService.SpaceHeating), Con("KAMB2", "CAMB.OUT", "EAMB.IN", EawTechnicalService.SpaceHeating) });
var ra = EawTechnicalSystemTopologyResolver.Resolve(amb);
Check(!ra.IsTopologicallyResolved, "ambiguous Plant ownership fails closed");
Check(ra.Ownership.Any(x => x.NodeId == "GAMB" && x.State == EawOwnershipState.AmbiguousMultiplePlants), "ambiguous generator ownership reported");
Check(ra.Findings.Any(x => x.Code == "EAW-TSR-010" && x.Severity == EawTopologyResolutionSeverity.Error), "ambiguous ownership diagnostic stable");

// 6) Connected but unowned physical nodes remain physically traceable but are not calculation-ready.
var unowned = Model(
    new[] { Emission("EU", EawTechnicalService.SpaceHeating) },
    new[] { new EawZoneEmissionAssignment(new ZoneId("ZU"), "EU", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, Src) },
    new[] { Circuit("CU", EawTechnicalService.SpaceHeating) },
    new[] { Generator("GU", EawTechnicalService.SpaceHeating) },
    Array.Empty<EawPlant>(),
    new[] { Con("KU1", "GU.OUT", "CU.IN", EawTechnicalService.SpaceHeating), Con("KU2", "CU.OUT", "EU.IN", EawTechnicalService.SpaceHeating) });
var ru = EawTechnicalSystemTopologyResolver.Resolve(unowned);
Check(ru.Paths.Single().GeneratorUnitIds.SequenceEqual(new[] { "GU" }), "unowned path still traces physical generator");
Check(ru.Paths.Single().State == EawResolvedPathState.UnresolvedOwnership, "unowned path state explicit");
Check(!ru.IsCalculationReady, "unowned path not calculation ready");
Check(ru.Findings.Any(x => x.Code == "EAW-TSR-040"), "unowned node diagnostic emitted");

// 7) Dispatch cannot claim a generator outside its Plant membership.
var dpolicy = new EawDispatchPolicy("D1", EawDispatchMode.AlternatePriority, Array.Empty<EawDispatchServicePriority>(),
    new[] { new EawGeneratorDispatchPriority("G2", EawTechnicalService.SpaceHeating, 1) }, Array.Empty<EawDispatchConstraint>(), Src);
var dispatchModel = Model(
    new[] { Emission("EDSP", EawTechnicalService.SpaceHeating) },
    new[] { new EawZoneEmissionAssignment(new ZoneId("ZDSP"), "EDSP", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, Src) },
    new[] { Circuit("CDSP", EawTechnicalService.SpaceHeating) },
    new[] { Generator("G1DSP", EawTechnicalService.SpaceHeating), Generator("G2", EawTechnicalService.SpaceHeating) },
    new[] { Plant("PDSP", EawTechnicalService.SpaceHeating, new[] { "G1DSP" }, new[] { "CDSP" }, "D1") },
    new[] { Con("KDSP1", "G1DSP.OUT", "CDSP.IN", EawTechnicalService.SpaceHeating), Con("KDSP2", "CDSP.OUT", "EDSP.IN", EawTechnicalService.SpaceHeating) },
    new[] { dpolicy });
var rdisp = EawTechnicalSystemTopologyResolver.Resolve(dispatchModel);
Check(rdisp.Findings.Any(x => x.Code == "EAW-TSR-014" && x.Severity == EawTopologyResolutionSeverity.Error), "dispatch containment fails closed");

// 8) H5056 bootstrap is directly consumable by the resolver; no H5056 solver output is required.
var zh = new ZoneId("ZH5056");
var h5056 = H505xTechnicalSystemBootstrap.Materialize(heatingDhw: new[]
{
    new H5056HeatingDhwDefinition(zh, H5056HeatingDhwPreset.EfhPvDirectElectric, "TEST:H5056:RESOLVE")
});
var rh = EawTechnicalSystemTopologyResolver.Resolve(h5056.Model);
Check(h5056.IsValid && rh.IsCalculationReady, "H5056 bootstrap -> topology resolver direct-local path");
Check(rh.Paths.Single().PlantIds.Count == 1, "H5056 zone-scoped Plant ownership preserved, not merged");

// 9) Normal central H5058 path resolves through hydronic cooling ownership.
var zc = new ZoneId("ZC5058");
var h5058 = H505xTechnicalSystemBootstrap.Materialize(cooling: new[]
{
    new H5058CoolingDefinition(new[] { zc }, H5058CoolingSystemKind.WaterCooledCentralCompression, "TEST:H5058:RESOLVE",
        StaticCoolingSystem: H5058StaticCoolingSystemKind.FanCoil8_14, NominalCoolingCapacityKilowatts: 20)
});
var rc = EawTechnicalSystemTopologyResolver.Resolve(h5058.Model);
Check(h5058.IsValid && rc.IsCalculationReady, "H5058 hydronic bootstrap -> topology resolver complete");
Check(rc.IsCooled(zc), "H5058 cooling ownership derives cooled state");

// 10) H5058 combined RLT/static branch remains partially unresolved at the explicit coil transfer seam.
var zr = new ZoneId("ZRLT");
var rlt = H505xTechnicalSystemBootstrap.Materialize(cooling: new[]
{
    new H5058CoolingDefinition(new[] { zr }, H5058CoolingSystemKind.RltPlusFanCoilCompression, "TEST:H5058:RLT",
        CoolingTopology: H5058CoolingTopology.CombinedRltAndStatic,
        RltCoolingMedium: H5058RltCoolingMediumKind.ChilledWater6_12,
        StaticCoolingSystem: H5058StaticCoolingSystemKind.FanCoil8_14,
        NominalCoolingCapacityKilowatts: 20)
});
var rrlt = EawTechnicalSystemTopologyResolver.Resolve(rlt.Model);
Check(rrlt.Paths.Count == 2, "combined RLT/static keeps two resolver paths");
Check(rrlt.Paths.Count(x => x.IsComplete) == 1, "combined RLT/static resolves static branch only");
Check(rrlt.Paths.Any(x => x.State == EawResolvedPathState.IncompletePhysicalPath), "RLT transfer seam remains fail-visible incomplete path");
Check(!rrlt.IsCalculationReady, "combined RLT/static is not falsely declared fully calculation-ready");

// 11) Explicit storage routing is traversed without changing the core topology model.
var zs = new ZoneId("ZSTORE");
var store = new EawStorageUnit("S1", "TEST.STORAGE", EawTechnicalService.SpaceHeating,
    new[]
    {
        new EawEnergyPort("S1.CHARGE", "S1", EawEnergyPortDirection.Input, EawEnergyDomain.Thermal, EawEnergyPortRole.StorageCharge, EawTechnicalService.SpaceHeating, EawTransferMedium.Water, "THERMAL", SourceId: Src),
        new EawEnergyPort("S1.DISCHARGE", "S1", EawEnergyPortDirection.Output, EawEnergyDomain.Thermal, EawEnergyPortRole.StorageDischarge, EawTechnicalService.SpaceHeating, EawTransferMedium.Water, "THERMAL", SourceId: Src),
    }, 500, Src);
var storageModel = Model(
    new[] { Emission("EST", EawTechnicalService.SpaceHeating) },
    new[] { new EawZoneEmissionAssignment(zs, "EST", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, Src) },
    new[] { Circuit("CST", EawTechnicalService.SpaceHeating) },
    new[] { Generator("GST", EawTechnicalService.SpaceHeating) },
    new[] { new EawPlant("PST", "TEST.PLANT", EawTechnicalService.SpaceHeating, new[] { "GST" }, new[] { "S1" }, new[] { "CST" }, null, Src) },
    new[]
    {
        Con("KST1", "GST.OUT", "S1.CHARGE", EawTechnicalService.SpaceHeating),
        Con("KST2", "S1.DISCHARGE", "CST.IN", EawTechnicalService.SpaceHeating),
        Con("KST3", "CST.OUT", "EST.IN", EawTechnicalService.SpaceHeating),
    }, storages: new[] { store });
var rst = EawTechnicalSystemTopologyResolver.Resolve(storageModel);
Check(rst.IsCalculationReady, "explicit generator -> storage -> circuit -> emission path complete");
Check(rst.Paths.Single().StorageUnitIds.SequenceEqual(new[] { "S1" }), "storage node retained in resolved service path");

// 12) Multiple explicitly connected generators in one Plant are preserved as one service branch.
var zg = new ZoneId("ZMULTIGEN");
var multiGen = Model(
    new[] { Emission("EMG", EawTechnicalService.SpaceHeating) },
    new[] { new EawZoneEmissionAssignment(zg, "EMG", EawTechnicalService.SpaceHeating, EawEmissionAllocationMode.FullService, 1.0, null, Src) },
    new[] { Circuit("CMG", EawTechnicalService.SpaceHeating) },
    new[] { Generator("GMA", EawTechnicalService.SpaceHeating), Generator("GMB", EawTechnicalService.SpaceHeating) },
    new[] { Plant("PMG", EawTechnicalService.SpaceHeating, new[] { "GMA", "GMB" }, new[] { "CMG" }) },
    new[]
    {
        Con("KMGA", "GMA.OUT", "CMG.IN", EawTechnicalService.SpaceHeating),
        Con("KMGB", "GMB.OUT", "CMG.IN", EawTechnicalService.SpaceHeating),
        Con("KMGE", "CMG.OUT", "EMG.IN", EawTechnicalService.SpaceHeating),
    });
var rmg = EawTechnicalSystemTopologyResolver.Resolve(multiGen);
Check(rmg.IsCalculationReady, "multi-generator Plant path complete when physical connections are explicit");
Check(rmg.Paths.Single().GeneratorUnitIds.SequenceEqual(new[] { "GMA", "GMB" }), "multi-generator identities preserved in one branch");

// 13) Orphan H5057-style circuit is retained without fabricating zone ownership.
var orphanCircuit = Circuit("CORPH", EawTechnicalService.AirHeating, EawTransferMedium.Air);
var orphanModel = Model(Array.Empty<EawEmissionSystem>(), Array.Empty<EawZoneEmissionAssignment>(), new[] { orphanCircuit },
    Array.Empty<EawGeneratorUnit>(), Array.Empty<EawPlant>(), Array.Empty<EawSystemConnection>());
var ro = EawTechnicalSystemTopologyResolver.Resolve(orphanModel);
Check(!ro.HasConditionedAssignments && ro.Paths.Count == 0, "orphan air circuit does not invent zone assignment");
Check(ro.Findings.Any(x => x.Code == "EAW-TSR-060"), "orphan physical inventory explicitly reported");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"FAILED: {failures.Count}/{checks}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

Console.WriteLine($"PASS: {checks}/{checks}");
return 0;
