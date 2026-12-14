using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Grasshopper.Components;
using GH_IO.Serialization;

static class Program
{
    private static int assertions;
    static void Check(bool ok, string reason)
    {
        assertions++;
        if (!ok) throw new Exception("FAILED Stage A: " + reason);
    }

    static EawSubsystemSelection D(string service, string? preset = null) => preset is null
        ? new(service, EawSubsystemAuthoringMode.NotInstalled, null, null, null, "TEST")
        : new(service, EawSubsystemAuthoringMode.PresetReference, preset, null, null, "TEST");
    static EawZoneServiceSelection S(string service, string preset) => new(service, EawSubsystemAuthoringMode.PresetReference, preset, null, "TEST");

    public static void Main()
    {
        // No Rhino installation is required. The provider-neutral graph is deliberately tiny.
        var model = new EawTechnicalSystemModel("fixture", Array.Empty<EawEmissionSystem>(), Array.Empty<EawZoneEmissionAssignment>(),
            Array.Empty<EawDistributionCircuit>(),
            new[] { new EawGeneratorUnit("GEN_SHARED_01", "AT2025.HEAT_PUMP", EawTechnicalService.SpaceHeating | EawTechnicalService.DomesticHotWater,
                Array.Empty<EawEnergyPort>(), Array.Empty<EawGeneratorCapability>(), "TEST") },
            Array.Empty<EawStorageUnit>(), Array.Empty<EawPlant>(), Array.Empty<EawSystemConnection>(), Array.Empty<EawDispatchPolicy>(), "TEST");
        var topology = EawTechnicalSystemTopologyResolver.Resolve(model);
        EawZoneTechnicalServiceOwnership Ownership(string zone, string source) => new(new ZoneId(zone), "Heating", EawTechnicalService.SpaceHeating,
            EawTechnicalSystemAuthoringState.CanonicalResolved, "AIR_WATER_HEAT_PUMP", source,
            Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), new[] { "GEN_SHARED_01" },
            Array.Empty<string>(), Array.Empty<string>(), "H5056", "TEST");
        var canonical = new EawTechnicalSystemProductionResolution("fixture", "BUILDING", model, topology,
            new[] { Ownership("Z1", "Building Default"), Ownership("Z2", "System Set 'Workset renamed' (priority 10)") },
            Array.Empty<EawTechnicalSystemAuthoringFinding>(), "H5056", true, "TEST");
        var defaultSelections = new EawSystemsSelectionSet(D("Heating", "AIR_WATER_HEAT_PUMP"), D("Cooling"), D("Ventilation"), D("DHW", "SHARED_HEATING_GENERATOR"));
        var defaults = new EawBuildingSystems("fixture", "fingerprint", false) { TechnicalSystemSelections = defaultSelections };

        var led = new H5059LightingDefinition(new ZoneId("Z1"), H5059LightingMethod.FastTrack, 1.0,
            H5059LuminaireType.DirectIndirectPendant, H5059LampType.LedUnspecified,
            H5059OccupancyControl.ManualOnAutoOff, H5059ConstantLightSystem.NonDimmable,
            false, null, null, "TEST");
        var realLighting = new EawLightingSystem("LED room", "test-led", false)
        { Definition = new EawLightingSystemDefinition(led, 1.0, "TEST") };
        var resolved = new EawBuildingSystems("fixture", "fingerprint", false) { Lighting = new[] { realLighting } };
        var custom = new EawZoneSystemBinding("Workset", "fp", false)
        {
            SystemLabel = "Workset renamed", SystemSetId = "persisted_17",
            ZoneSet = new EawZoneSet("", "", false) { ModelId = "BUILDING", ZoneIds = new[] { "Z2" } },
            Priority = 10, Heating = S("Heating", "AIR_WATER_HEAT_PUMP")
        };
        var lib = PhysicalSystemLibraryRuntime.Resolve(new[] { custom }, canonical, defaults, resolved, new[] { "Z1", "Z2" });
        Check(lib.SchemaVersion == EawPhysicalSystemLibrary.CurrentSchemaVersion, "library version");
        Check(lib.ProjectSystems.Count == 2, "mandatory Default + one custom instance");
        var def = lib.ProjectSystems.Single(x => x.SystemSetId == SystemSetIdentityFacade.Default);
        var work = lib.ProjectSystems.Single(x => x.SystemSetId == "persisted_17");
        Check(work.Id == "PROJECT/SYSTEM/persisted_17", "project identity independent of name");
        Check(def.Services.Select(x => x.Service).SequenceEqual(new[] { "Heating", "Cooling", "Ventilation", "DHW", "Lighting" }), "five default service descriptors");
        Check(lib.BuiltInTemplates.Any(x => x.Service == "DHW" && x.PresetId == "SHARED_HEATING_GENERATOR"), "DHW registered");
        Check(lib.BuiltInTemplates.Any(x => x.Service == "Lighting" && x.PresetId == "H5059_PROVIDER"), "Lighting registered");
        Check(lib.Equipment.Count(x => x.Id == "GEN_SHARED_01") == 1, "shared generator has one physical ID");
        var heater = def.Services.Single(x => x.Service == "Heating");
        var dhw = def.Services.Single(x => x.Service == "DHW");
        Check(heater.EquipmentIds.Contains("GEN_SHARED_01"), "Heating owns canonical generator");
        Check(dhw.EquipmentIds.Contains("GEN_SHARED_01"), "DHW reuses exact Heating generator, not a copy");
        Check(!dhw.IsCanonicalResolved, "DHW numerical claim is not fabricated");
        Check(lib.ZoneServiceLinks.Single(x => x.ZoneId == "Z2" && x.Service == "Heating").EquipmentIds.SequenceEqual(new[] { "GEN_SHARED_01" }), "zone-specific owned equipment IDs for overridden set");
        Check(lib.Equipment.Single(x => x.Id == "GEN_SHARED_01").ServiceInstanceIds.Count == 3,
            "generator referenced by default Heating, custom Heating and default DHW");
        Check(lib.ZoneServiceLinks.Any(x => x.ZoneId == "Z1" && x.Service == "DHW" && x.EquipmentIds.Contains("GEN_SHARED_01")),
            "default DHW zone link");
        Check(lib.ZoneServiceLinks.Any(x => x.ZoneId == "Z2" && x.Service == "DHW" && x.EquipmentIds.SequenceEqual(new[] { "GEN_SHARED_01" })),
            "default shared DHW follows overridden final Heating owner in Z2");
        Check(lib.Equipment.Count(x => x.Role == "Lighting") == 1, "only resolved per-zone Lighting is registered");
        Check(def.Services.Single(x => x.Service == "Lighting").ZoneIds.SequenceEqual(new[] { "Z1" }), "Lighting zone is source-owned");
        Check(def.Services.Single(x => x.Service == "Lighting").EquipmentIds.Single().StartsWith("H5059/LIGHTING/Z1/", StringComparison.Ordinal), "Lighting references H5059 segment fingerprint");
        Check(SystemSetIdentityFacade.FromLegacyName("Default") == SystemSetIdentityFacade.Default, "legacy default migrated without new ID");
        Check(SystemSetIdentityFacade.FromLegacyName("Floor 4") == SystemSetIdentityFacade.FromLegacyName("Floor 4"), "legacy migration deterministic");
        Check(SystemSetIdentityFacade.FromLegacyName("Floor 4") != SystemSetIdentityFacade.FromLegacyName("Floor 5"), "different legacy sets don't collide");
        Check(SystemSetIdentityFacade.FromSerialized(null, "Floor 4") == SystemSetIdentityFacade.FromLegacyName("Floor 4"),
            "old GH archive without ID uses deterministic migration");
        Check(SystemSetIdentityFacade.FromSerialized("persisted", "Renamed") == "persisted",
            "new GH archive preserves ID across visible rename");
        Check(SystemSetIdentityFacade.FromSerialized("", "Floor 4") == SystemSetIdentityFacade.FromLegacyName("Floor 4"),
            "empty serialized ID is migrated safely");
        Check(!string.IsNullOrEmpty(SystemSetIdentityFacade.CreateProjectId()), "new sets have persistent GUIDs");
        var renamed = custom with { SystemLabel = "Another name" };
        var libRenamed = PhysicalSystemLibraryRuntime.Resolve(new[] { renamed }, canonical, defaults, resolved, new[] { "Z1", "Z2" });
        Check(libRenamed.ProjectSystems.Single(x => x.SystemSetId == "persisted_17").Id == work.Id,
            "renamed System Set retains identity");
        var duplicateId = new EawZoneSystemBinding("Dup", "fp", false) { SystemLabel = "Duplicate", SystemSetId = "persisted_17", ZoneSet = custom.ZoneSet };
        var collision = PhysicalSystemLibraryRuntime.Resolve(new[] { custom, duplicateId }, canonical, defaults, resolved, new[] { "Z1", "Z2" });
        Check(collision.Findings.Any(x => x.Contains("EAW-STAGEA-IDENTITY-002")), "duplicate stable ID detected");
        Check(collision.ProjectSystems.Count == 2, "collision does not replicate physical system");
        // One additional unbound DHW request must not masquerade as an H5056 numerical result.
        var unbound = custom with { Dhw = S("DHW", "SHARED_HEATING_GENERATOR") };
        var libUnbound = PhysicalSystemLibraryRuntime.Resolve(new[] { unbound }, canonical, defaults, resolved, new[] { "Z1", "Z2" });
        Check(libUnbound.Findings.Any(x => x.Contains("EAW-STAGEA-DHW-010")), "custom DHW unbound explicitly reported");
        Check(libUnbound.ProjectSystems.Single(x => x.SystemSetId == "persisted_17").Services.Single(x => x.Service == "DHW").State
            == EawPhysicalSystemInstanceState.Incomplete, "unbound custom DHW is incomplete");
        var existingCall = PhysicalSystemLibraryRuntime.Resolve(new[] { custom }, canonical);
        Check(existingCall.ProjectSystems.Count == 1, "legacy two-argument caller stays supported");


        // Two independently authored H5059 segment shares are preserved in the same zone.
        var secondLed = realLighting with { ValueFingerprint = "test-led-second" };
        var twoLightDefinitions = resolved with { Lighting = new[] { realLighting, secondLed } };
        var twoLights = PhysicalSystemLibraryRuntime.Resolve(new[] { custom }, canonical, defaults, twoLightDefinitions,
            new[] { "Z1", "Z2" });
        Check(twoLights.Equipment.Count(x => x.Role == "Lighting") == 2, "two H5059 lighting segments registered");
        Check(twoLights.ZoneServiceLinks.Single(x => x.ZoneId == "Z1" && x.Service == "Lighting").EquipmentIds.Count == 2,
            "both H5059 lighting segments owned by the correct zone");
        Check(twoLights.ZoneServiceLinks.All(x => x.ZoneId != "Z2" || x.Service != "Lighting"),
            "H5059 Lighting is not silently broadcast into another zone");

        // Zone-specific canonical equipment must not leak across a multi-generator Default set.
        var secondGenerator = new EawGeneratorUnit("GEN_SECOND_02", "AT2025.DISTRICT_HEAT",
            EawTechnicalService.SpaceHeating | EawTechnicalService.DomesticHotWater,
            Array.Empty<EawEnergyPort>(), Array.Empty<EawGeneratorCapability>(), "TEST");
        var twoGenerators = model with { GeneratorUnits = model.GeneratorUnits.Concat(new[] { secondGenerator }).ToArray() };
        var twoOwners = canonical with
        {
            CanonicalModel = twoGenerators,
            ZoneServices = new[]
            {
                Ownership("Z1", "Building Default"),
                Ownership("Z3", "Building Default") with { GeneratorUnitIds = new[] { "GEN_SECOND_02" } }
            }
        };
        var two = PhysicalSystemLibraryRuntime.Resolve(Array.Empty<EawZoneSystemBinding>(), twoOwners,
            defaults, resolved, new[] { "Z1", "Z3" });
        Check(two.Equipment.Count(x => x.Role == "Generator") == 2, "independent generators exist once each");
        Check(two.ZoneServiceLinks.Single(x => x.ZoneId == "Z1" && x.Service == "Heating").EquipmentIds.SequenceEqual(new[] { "GEN_SHARED_01" }),
            "zone Z1 references only its own generator");
        Check(two.ZoneServiceLinks.Single(x => x.ZoneId == "Z3" && x.Service == "Heating").EquipmentIds.SequenceEqual(new[] { "GEN_SECOND_02" }),
            "zone Z3 references only its own generator");
        Check(two.ZoneServiceLinks.Single(x => x.ZoneId == "Z3" && x.Service == "DHW").EquipmentIds.SequenceEqual(new[] { "GEN_SECOND_02" }),
            "shared DHW Z3 follows its own Heating generator, not all generators in set");
        Check(two.ZoneServiceLinks.Single(x => x.ZoneId == "Z1" && x.Service == "DHW").EquipmentIds.SequenceEqual(new[] { "GEN_SHARED_01" }),
            "shared DHW Z1 follows its own Heating generator");
        var noGraph = PhysicalSystemLibraryRuntime.Resolve(Array.Empty<EawZoneSystemBinding>(), null, defaults, resolved,
            new[] { "Z1" });
        Check(!noGraph.Equipment.Any(x => x.Role == "Generator"), "no canonical graph means no fabricated generator");
        Check(!noGraph.ProjectSystems.Single().Services.Single(x => x.Service == "Heating").IsCanonicalResolved,
            "preset without graph never claims canonical closure");

        Console.WriteLine($"STAGE_A_ARCHITECTURE_VALIDATION_PASS ({assertions} assertions)");
    }
}
