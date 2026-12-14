using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

var fails = new List<string>();
var checks = 0;
void Check(bool ok, string name, string detail = "")
{
    checks++;
    if (ok) Console.WriteLine($"PASS {name}");
    else fails.Add($"FAIL {name}: {detail}");
}

// 1) Every registered H5056 preset can be projected into the canonical contracts without
//    reading any validation-result vector or changing production H5056 behaviour.
foreach (var metadata in H5056HeatingDhwCatalog.All)
{
    var zone = new ZoneId($"Z_{(int)metadata.Preset:D2}");
    var def = new H5056HeatingDhwDefinition(zone, metadata.Preset, $"TEST:{metadata.Preset}");
    var result = H505xTechnicalSystemBootstrap.Materialize(heatingDhw: new[] { def });
    Check(result.IsValid, $"H5056 bootstrap {metadata.Preset}", string.Join(" | ", result.Validation.Findings.Where(x => x.IsError).Select(x => x.Message)));
    Check(result.Model.IsHeated(zone), $"H5056 {metadata.Preset} conditioning derived from emission");
    Check(result.Model.ZoneEmissionAssignments.Count == 1, $"H5056 {metadata.Preset} one explicit zone/emission assignment");
    Check(result.Model.GeneratorUnits.Count >= 1, $"H5056 {metadata.Preset} generator unit materialized");
    Check(result.Model.Plants.Count == 1, $"H5056 {metadata.Preset} plant assembly materialized");
}

var directZone = new ZoneId("Z_DIRECT");
var directResult = H505xTechnicalSystemBootstrap.Materialize(heatingDhw: new[]
{
    new H5056HeatingDhwDefinition(directZone, H5056HeatingDhwPreset.EfhPvDirectElectric, "TEST:DIRECT")
});
Check(directResult.Model.Circuits.Count == 0, "direct electric does not fabricate hydronic circuit", directResult.Model.Circuits.Count.ToString());
Check(directResult.Model.Emissions.Single().SupplyMode == EawEmissionSupplyMode.DirectLocal, "direct electric emission uses DirectLocal supply mode");
Check(directResult.Model.Connections.Count == 1, "direct electric generator connects directly to emission", directResult.Model.Connections.Count.ToString());

var bivalentZone = new ZoneId("Z_BIV");
var bivalent = H505xTechnicalSystemBootstrap.Materialize(heatingDhw: new[]
{
    new H5056HeatingDhwDefinition(bivalentZone, H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler, "TEST:BIV")
    {
        Overrides = new H5056SystemOverrides(HeatPumpBivalenceTemperatureCelsius: -5.0)
    }
});
Check(bivalent.IsValid, "bivalent H5056 bootstrap valid", string.Join(" | ", bivalent.Validation.Findings.Where(x => x.IsError).Select(x => x.Message)));
Check(bivalent.Model.GeneratorUnits.Count == 2, "bivalent topology keeps two physical generator units", bivalent.Model.GeneratorUnits.Count.ToString());
Check(bivalent.Model.DispatchPolicies.Single().Mode == EawDispatchMode.BivalentAlternative, "bivalent topology uses explicit dispatch policy");
Check(bivalent.Model.DispatchPolicies.Single().Constraints.Any(x => x.Kind == EawDispatchConstraintKind.BalancePointTemperature && x.Value == -5.0), "bivalence temperature stays dispatch constraint");

var storageZone = new ZoneId("Z_STORAGE");
var withStorage = H505xTechnicalSystemBootstrap.Materialize(heatingDhw: new[]
{
    new H5056HeatingDhwDefinition(storageZone, H5056HeatingDhwPreset.EfhSolarThermalWoodChip, "TEST:STORAGE")
    {
        StorageTopology = new[] { new H5056StorageTopologyDescriptor(H5056StorageServiceRole.Combined, "BUFFER", 500.0, "BOILER_ROOM", "TEST:STORAGE:SOURCE") }
    }
});
Check(withStorage.IsValid, "storage bootstrap valid", string.Join(" | ", withStorage.Validation.Findings.Where(x => x.IsError).Select(x => x.Message)));
Check(withStorage.Model.StorageUnits.Count == 1, "storage is independent canonical node");
Check(withStorage.Model.StorageUnits.Single().Ports.Count == 2, "storage exposes charge/discharge ports");
Check(withStorage.Findings.Any(x => x.Code == "H505X-BOOT-102"), "unresolved storage hydraulic routing is fail-visible");

// 2) H5057 is a physical air-distribution circuit. H5057RltDefinition does not own zone membership,
//    therefore the bootstrap must not invent zone assignments.
var rlt = new H5057RltDefinition(
    new VentilationId("RLT_01"),
    H5057SystemKind.VariableVolumeProcess,
    H5057ConditioningKind.HeatingHumidificationCooling,
    "TEST:H5057");
var rltResult = H505xTechnicalSystemBootstrap.Materialize(rlt: new[] { rlt });
Check(rltResult.IsValid, "H5057 bootstrap valid", string.Join(" | ", rltResult.Validation.Findings.Where(x => x.IsError).Select(x => x.Message)));
Check(rltResult.Model.Circuits.Count == 1 && rltResult.Model.Circuits[0].Medium == EawTransferMedium.Air, "H5057 becomes air distribution circuit");
Check(rltResult.Model.ZoneEmissionAssignments.Count == 0, "H5057 does not guess zone membership");
Check(rltResult.Findings.Any(x => x.Code == "H505X-BOOT-201"), "H5057 missing zone mapping is explicit");

// 3) H5058 central hydronic cooling and direct-DX cooling are distinct physical topologies.
var coolZones = new[] { new ZoneId("C01"), new ZoneId("C02") };
var centralCooling = new H5058CoolingDefinition(
    coolZones,
    H5058CoolingSystemKind.WaterCooledCentralCompression,
    "TEST:H5058:CENTRAL",
    StaticCoolingSystem: H5058StaticCoolingSystemKind.FanCoil8_14,
    NominalCoolingCapacityKilowatts: 50.0);
var centralResult = H505xTechnicalSystemBootstrap.Materialize(cooling: new[] { centralCooling });
Check(centralResult.IsValid, "H5058 central cooling bootstrap valid", string.Join(" | ", centralResult.Validation.Findings.Where(x => x.IsError).Select(x => x.Message)));
Check(centralResult.Model.IsCooled(coolZones[0]) && centralResult.Model.IsCooled(coolZones[1]), "cooling state derived from emission assignments");
Check(centralResult.Model.Circuits.Single().Medium == EawTransferMedium.Water, "central cooling uses hydronic circuit");
Check(centralResult.Model.Connections.Count == 3, "central cooling generator/circuit/two emissions connected", centralResult.Model.Connections.Count.ToString());

var dxZone = new ZoneId("DX01");
var directDx = new H5058CoolingDefinition(
    new[] { dxZone },
    H5058CoolingSystemKind.AirCooledRoomCompression,
    "TEST:H5058:DX",
    StaticCoolingSystem: H5058StaticCoolingSystemKind.DirectExpansion,
    RoomUnitKind: H5058RoomUnitKind.SingleSplit,
    NominalCoolingCapacityKilowatts: 5.0);
var dxResult = H505xTechnicalSystemBootstrap.Materialize(cooling: new[] { directDx });
Check(dxResult.IsValid, "H5058 direct DX bootstrap valid", string.Join(" | ", dxResult.Validation.Findings.Where(x => x.IsError).Select(x => x.Message)));
Check(dxResult.Model.Circuits.Single().Medium == EawTransferMedium.Refrigerant, "split/DX uses refrigerant circuit");
Check(dxResult.Model.Emissions.Single().SupplyMode == EawEmissionSupplyMode.RefrigerantCircuit, "split/DX emission uses refrigerant supply mode");
Check(dxResult.Model.Connections.Count == 2, "split/DX generator -> refrigerant circuit -> indoor emission", dxResult.Model.Connections.Count.ToString());

var combinedCooling = new H5058CoolingDefinition(
    new[] { new ZoneId("COMB01") },
    H5058CoolingSystemKind.RltPlusFanCoilCompression,
    "TEST:H5058:COMBINED",
    CoolingTopology: H5058CoolingTopology.CombinedRltAndStatic,
    RltCoolingMedium: H5058RltCoolingMediumKind.ChilledWater6_12,
    StaticCoolingSystem: H5058StaticCoolingSystemKind.FanCoil8_14,
    NominalCoolingCapacityKilowatts: 20.0);
var combinedResult = H505xTechnicalSystemBootstrap.Materialize(cooling: new[] { combinedCooling });
Check(combinedResult.IsValid, "H5058 combined RLT/static bootstrap valid", string.Join(" | ", combinedResult.Validation.Findings.Where(x => x.IsError).Select(x => x.Message)));
Check(combinedResult.Model.Emissions.Count == 2, "combined cooling retains two emission branches", combinedResult.Model.Emissions.Count.ToString());
Check(combinedResult.Model.Circuits.Count == 2, "combined cooling retains static and air circuits", combinedResult.Model.Circuits.Count.ToString());
Check(combinedResult.Findings.Any(x => x.Code == "H505X-BOOT-301"), "RLT cooling-coil transfer seam is explicit");

// 4) Core graph validator: bad port direction/domain must fail rather than being silently normalized.
var badModel = new EawTechnicalSystemModel(
    "bad",
    Array.Empty<EawEmissionSystem>(),
    Array.Empty<EawZoneEmissionAssignment>(),
    new[]
    {
        new EawDistributionCircuit("C", "TEST", EawTechnicalService.SpaceHeating, EawTransferMedium.Water,
            new[] { new EawEnergyPort("C.OUT", "C", EawEnergyPortDirection.Output, EawEnergyDomain.Thermal, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceHeating, EawTransferMedium.Water, "THERMAL", SourceId: "TEST") },
            40, 30, EawThermalQualityClass.LowTemperature, null, null, "TEST")
    },
    new[]
    {
        new EawGeneratorUnit("G", "TEST", EawTechnicalService.SpaceHeating,
            new[] { new EawEnergyPort("G.OUT", "G", EawEnergyPortDirection.Output, EawEnergyDomain.Thermal, EawEnergyPortRole.UsefulService, EawTechnicalService.SpaceHeating, EawTransferMedium.Water, "THERMAL", SourceId: "TEST") },
            new[] { new EawGeneratorCapability(EawTechnicalService.SpaceHeating, "G.OUT", 5) }, "TEST")
    },
    Array.Empty<EawStorageUnit>(),
    Array.Empty<EawPlant>(),
    new[] { new EawSystemConnection("BAD", "C.OUT", "G.OUT", EawTechnicalService.SpaceHeating, "TEST") },
    Array.Empty<EawDispatchPolicy>(),
    "TEST");
var badValidation = EawTechnicalSystemValidator.Validate(badModel);
Check(!badValidation.IsValid && badValidation.Findings.Any(x => x.Code == "EAW-TS-025"), "validator fails closed on output -> output connection");

if (fails.Count > 0)
{
    Console.Error.WriteLine($"FAILED: {fails.Count}/{checks}");
    foreach (var failure in fails) Console.Error.WriteLine(failure);
    return 1;
}
Console.WriteLine($"PASS: {checks}/{checks}");
return 0;
