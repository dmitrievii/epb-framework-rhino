using System.Reflection;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

var failures = new List<string>();
void Check(bool condition, string name, string detail = "")
{
    Console.WriteLine($"{(condition ? "PASS" : "FAIL")} {name}{(string.IsNullOrWhiteSpace(detail) ? "" : ": " + detail)}");
    if (!condition) failures.Add(name + (string.IsNullOrWhiteSpace(detail) ? "" : ": " + detail));
}

var model = new BuildingModelSnapshot
{
    ModelId = "NO-HEAT-R6",
    IsValid = true,
    Zones = new[]
    {
        new ZoneRecord
        {
            ZoneId = "ZN_NO_HEAT",
            BuildingId = "B1",
            StoreyId = "S1",
            ExternalKey = "No heating zone",
            FloorAreaM2 = 100,
            VolumeM3 = 300,
            LevelIndex = 0,
            ComponentIndex = 0,
        },
    },
};
var uses = new Dictionary<string, EawUseContextDefinition>(StringComparer.Ordinal)
{
    ["ZN_NO_HEAT"] = new("WG_1_2", 20.0, null, "TEST"),
};
var owner = new EawHourlyZoneSystemOwnership(
    "ZN_NO_HEAT",
    HeatingSystemInstalled: false,
    CoolingSystemInstalled: false,
    LightingSystemAssigned: false,
    MechanicalVentilationInstalled: false,
    MechanicalOutdoorAirflowCubicMetresPerSecond: null,
    SensibleHeatRecoveryEfficiency: null,
    SummerBypassAvailable: false,
    Source: "TEST_NOT_INSTALLED",
    Diagnostics: Array.Empty<string>());
var ownership = new EawHourlySystemOwnershipSet(
    new Dictionary<string, EawHourlyZoneSystemOwnership>(StringComparer.Ordinal) { ["ZN_NO_HEAT"] = owner },
    Array.Empty<string>());
var capacities = new Dictionary<string, EawZoneThermalCapacityResolution>(StringComparer.Ordinal)
{
    ["ZN_NO_HEAT"] = new(
        "ZN_NO_HEAT", 300, 30_000_000, 100_000, 27.7777777778,
        Array.Empty<EawZoneThermalCapacityContribution>(), "TEST", Array.Empty<string>()),
};
var diagnostics = new List<EawDiagnosticEntry>();
var buildZones = typeof(At2025AuthoringRuntime).GetMethod("BuildZones", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new InvalidOperationException("StageC BuildZones not found.");
var zones = (IReadOnlyList<EawUseZone>?)buildZones.Invoke(null, new object[] { model, uses, ownership, capacities, diagnostics })
    ?? throw new InvalidOperationException("StageC BuildZones returned null.");
var zone = zones.Single();
Check(zone.IsHeated, "AT useful heating need stays active when Heating is NOT_INSTALLED");
Check(!zone.IsCooled, "No installed cooling stays inactive in AT monthly zone contract");
Check(zone.IsConditioned, "Zone does not trigger EAW-ZONE-008", $"H={zone.IsHeated}; C={zone.IsCooled}");

var notInstalled = new EawSubsystemSelection("Heating", EawSubsystemAuthoringMode.NotInstalled, null, null, null, "TEST");
var systems = new EawBuildingSystems("No heating", "NO-HEAT-SYS", false)
{
    ZoneSubsystemSelections = new[]
    {
        new EawZoneSubsystemSelectionSet("ZN_NO_HEAT", notInstalled, null, null, "TEST", "TEST", "TEST"),
    },
};
var systemDiagnostics = new List<EawDiagnosticEntry>();
var defs = BuildingModelComponentRuntime.MaterializeModelDefinitions(systems, Array.Empty<VentilationDefinition>(), zones, systemDiagnostics);
Check(defs.HeatingDhw.Count == 0, "No H5056 definition is fabricated for explicit NOT_INSTALLED");
Check(!systemDiagnostics.Any(x => x.Code == "EAW-GH-SYS-431" && string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)),
    "Explicit NOT_INSTALLED suppresses false EAW-GH-SYS-431", string.Join(" | ", systemDiagnostics.Select(x => $"{x.Severity}:{x.Code}:{x.Message}")));
Check(systemDiagnostics.Any(x => x.Code == "EAW-GH-SYS-436"), "No-heating ownership emits explicit informational evidence");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"HOTFIX25 REPAIR6 NO-HEATING TEST FAILED: {failures.Count}");
    foreach (var f in failures) Console.Error.WriteLine(f);
    return 1;
}
Console.WriteLine("HOTFIX25 REPAIR6 NO-HEATING TEST PASS");
return 0;
