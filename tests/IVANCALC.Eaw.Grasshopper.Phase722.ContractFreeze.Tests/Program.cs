using IVANCALC.Eaw.Grasshopper.Runtime;

var failures = new List<string>();
var checks = 0;

CheckNoThrow(EawComponentContractFreeze.ValidateOrThrow, "manifest validates");
var freeze = EawComponentContractFreeze.Current;
Check(freeze.Components.Count == 85, "85 frozen component GUIDs", freeze.Components.Count.ToString());
Check(freeze.Components.Select(x => x.ComponentGuid).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 85, "GUIDs unique", "unique=" + freeze.Components.Select(x => x.ComponentGuid).Distinct(StringComparer.OrdinalIgnoreCase).Count());
Check(freeze.CanonicalContractComponents == 51, "51 Phase-4 canonical contracts retained", freeze.CanonicalContractComponents.ToString());
Check(freeze.Components.All(x => string.Equals(x.CurrentExposure, x.BaselineEffectiveExposure, StringComparison.OrdinalIgnoreCase)), "Stage A exposure is no-op", string.Join(" | ", freeze.Components.Where(x => !string.Equals(x.CurrentExposure, x.BaselineEffectiveExposure, StringComparison.OrdinalIgnoreCase)).Select(x => x.ClassName)));
Check(freeze.FrozenPhysicsTrees.Count == 8, "eight physics/normative trees frozen", freeze.FrozenPhysicsTrees.Count.ToString());

Policy("WeatherDataComponent", "LegacyShimAfterReplacement", "B", "Climate");
Policy("UseContextComponent", "LegacyShimAfterReplacement", "B", "Indoor Conditions");
Policy("OccupancyProfileComponent", "LegacyShimAfterReplacement", "B", "Indoor Conditions");
Policy("EawGeometryOpaqueConstructionComponent", "NewCanonicalWithLegacyShim", "B", "Opaque Construction");
Policy("EawGeometryWindowConstructionComponent", "NewCanonicalWithLegacyShim", "B", "Window Construction");
Policy("EawProjectModelComponent", "LegacyShimAfterReplacement", "C", "EPB Model");
Policy("ResolvedEpbModelComponent", "LegacyShimAfterReplacement", "C", "EPB Model");
Policy("EpbThermalBalanceComponent", "LegacyShimAfterReplacement", "C", "Calculate");
Policy("HourlySystemContextComponent", "LegacyShimAfterReplacement", "D", "Systems");
Policy("AdaptiveControlSignalsComponent", "ValidationOnlyAfterReplacement", "E", "Adaptive Signals — Validation");

var zone = EawComponentContractFreeze.Component(Guid.Parse("A37A4E9A-AB61-4D9F-9BB1-2E183C06F6D3"));
Check(zone.ClassName == "ZoneGeneratorComponent", "Zone Generator is canonical class for shared real/stub GUID", zone.ClassName);
Check(zone.CompileTimeAliases?.Any(x => x.ClassName == "ZoneGeneratorWorkflowStubComponent") == true, "Zone Generator strict-stub alias recorded", string.Join(',', zone.CompileTimeAliases?.Select(x => x.ClassName) ?? Array.Empty<string>()));

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 7.22 STAGE A CONTRACT FREEZE FAILED: {failures.Count}/{checks}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}
Console.WriteLine($"PHASE 7.22 STAGE A CONTRACT FREEZE PASS: {checks} checks");
return 0;

void Policy(string className, string policy, string stage, string successor)
{
    var item = EawComponentContractFreeze.Component(className);
    Check(item.MigrationPolicy == policy, $"{className} policy", item.MigrationPolicy);
    Check(item.TargetStage == stage, $"{className} target stage", item.TargetStage);
    Check(item.SuccessorConcept == successor, $"{className} successor", item.SuccessorConcept);
}

void CheckNoThrow(Action action, string name)
{
    checks++;
    try { action(); }
    catch (Exception ex) { failures.Add($"FAIL {name}: {ex}"); }
}

void Check(bool ok, string name, string detail)
{
    checks++;
    if (!ok) failures.Add($"FAIL {name}: {detail}");
}
