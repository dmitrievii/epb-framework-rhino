using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Contracts;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;

var failures = new List<string>();
void Check(bool ok, string name, string detail) { if (!ok) failures.Add($"FAIL {name}: {detail}"); }
bool Near(double a, double b, double tol = 1e-12) => Math.Abs(a - b) <= tol;

var catalog = GrasshopperContractCatalog.LoadFrozenV1();
var components = catalog.Components.Components;
Check(components.Count == 51, "canonical count", $"count={components.Count}");
Check(components.All(c => !c.Name.StartsWith("EAW ", StringComparison.OrdinalIgnoreCase)), "display-name prefix", "A displayed component name still starts with EAW.");

Check(components.All(c => c.ContractId != "eaw.project.use-profile"), "use-profile component removed", "Redundant Use Profile component remains in the public contract.");
var metadata = components.Single(c => c.ContractId == "eaw.project.metadata");
Check(metadata.Inputs.All(x => x.Name != "Building Category") && metadata.Inputs.Single(x => x.Name == "Name").Required == false, "project metadata pruning", string.Join(",", metadata.Inputs.Select(x => x.Name)));
var model = components.Single(c => c.ContractId == "eaw.project.model");
Check(model.Inputs.Select(x => x.Name).SequenceEqual(new[] { "Location", "Building", "Systems", "Project Metadata" }) && !model.Inputs[3].Required, "optional project metadata", string.Join(",", model.Inputs.Select(x => x.Name)));
var location = components.Single(c => c.ContractId == "eaw.project.location");
Check(location.Inputs.Select(x => x.Name).SequenceEqual(new[] { "Place", "KGNR", "Elevation", "Climate Basis" }) && !location.Inputs[0].Required, "location contract", string.Join(",", location.Inputs.Select(x => x.Name)));
var zoneUse = components.Single(c => c.ContractId == "eaw.profile.zone-use");
Check(zoneUse.Inputs.All(x => x.Name != "Override Policy") && zoneUse.Inputs[0].Name == "Profile" && zoneUse.Inputs[0].DataType == "CatalogId", "zone-use direct profile contract", string.Join(",", zoneUse.Inputs.Select(x => x.Name)));
var window = components.Single(c => c.ContractId == "eaw.geometry.window");
Check(window.Inputs.All(x => x.Name != "Boundary Type"), "window outdoor boundary default", string.Join(",", window.Inputs.Select(x => x.Name)));
var solarThermal = components.Single(c => c.ContractId == "eaw.renewable.solar-thermal");
Check(solarThermal.Inputs.All(x => !x.Name.Contains("Collector Type", StringComparison.OrdinalIgnoreCase)), "solar-thermal one-item selector", string.Join(",", solarThermal.Inputs.Select(x => x.Name)));
Check(components.Any(c => c.ContractId == "eaw.geometry.material-layer"), "material-layer producer", "Material Layer public component missing.");
var lighting = components.Single(c => c.ContractId == "eaw.profile.lighting");
Check(lighting.Inputs.All(x => x.Name != "Declared BelEB"), "lighting validation-only input removal", string.Join(",", lighting.Inputs.Select(x => x.Name)));
var lightingMode = EawStandardControlCatalog.ForComponent("eaw.profile.lighting").Single(x => x.InputSlot == 1);
Check(lightingMode.Items?.Select(x => x.Expression).SequenceEqual(new[] { "\"FastTrack\"", "\"Benchmark\"" }) == true,
    "lighting production modes", string.Join(",", lightingMode.Items?.Select(x => x.Expression) ?? Array.Empty<string>()));
var thermalBridge = components.Single(c => c.ContractId == "eaw.geometry.thermal-bridge");
Check(thermalBridge.Inputs.All(x => x.Name != "Value Source" && x.Name != "Construction ID") && thermalBridge.Inputs.Single(x => x.Name == "Calculated Value").Required,
    "thermal-bridge public route", string.Join(",", thermalBridge.Inputs.Select(x => x.Name)));
var opaqueBoundary = EawStandardControlCatalog.ForComponent("eaw.geometry.opaque-surface").Single(x => x.InputSlot == 3);
Check(opaqueBoundary.Items?.Select(x => x.Expression).SequenceEqual(new[] { "\"OutdoorAir\"", "\"Ground\"", "\"UnconditionedSpace\"", "\"AdjacentConditionedZone\"", "\"AdjacentBuilding\"" }) == true,
    "opaque boundary fail-closed selector", string.Join(",", opaqueBoundary.Items?.Select(x => x.Expression) ?? Array.Empty<string>()));

Check(B8110PublicWindowCatalog.TryResolve("B01", out var b01) && Near(b01.ThermalTransmittanceWattsPerSquareMetreKelvin, 1.1) && Near(b01.SolarEnergyTransmittance, 0.65) && Near(b01.VisibleTransmittance, 0.81),
    "window B01", b01?.ToString() ?? "unresolved");
Check(B8110PublicWindowCatalog.TryResolve("H01+H05", out var h05) && Near(h05.ThermalTransmittanceWattsPerSquareMetreKelvin, 2.7) && Near(h05.SolarEnergyTransmittance, 0.60) && Near(h05.VisibleTransmittance, 0.75),
    "H05 modifier", h05?.ToString() ?? "unresolved");
Check(!B8110PublicWindowCatalog.TryResolve("H05", out _), "H05 not standalone", "Standalone H05 must not resolve.");

Check(B8110PublicSolarProtectionCatalog.TryResolve("INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3", 0.65, out var s1, out _) && Near(s1.TotalSolarEnergyTransmittance, 0.30), "Table21 g>=0.45", s1?.ToString() ?? "unresolved");
Check(B8110PublicSolarProtectionCatalog.TryResolve("INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3", 0.35, out var s2, out _) && Near(s2.TotalSolarEnergyTransmittance, 0.25), "Table21 g<0.45", s2?.ToString() ?? "unresolved");
Check(!B8110PublicSolarProtectionCatalog.TryResolve("INTERNAL_SLAT_CLASS1_TEXTILE_CLASS2_OR_FILM_TV_6_18", 0.35, out _, out var glareReason) && glareReason?.Contains("glare", StringComparison.OrdinalIgnoreCase) == true,
    "Table21 glare-only fail-closed", glareReason ?? "no reason");

var r1 = B8110PublicVentilationCatalog.ResolveHeatRecovery(UsageProfileGroup.Residential, "COUNTERFLOW_NO_MOISTURE", "2018_PLUS");
var r2 = B8110PublicVentilationCatalog.ResolveHeatRecovery(UsageProfileGroup.Residential, "COUNTERFLOW_WITH_MOISTURE", "2018_PLUS");
Check(Near(r1.TemperatureEfficiency, 0.75) && r1.MoistureEfficiency is null, "residential HR dry", r1.ToString());
Check(Near(r2.TemperatureEfficiency, 0.65) && Near(r2.MoistureEfficiency ?? -1, 0.50), "residential HR moisture", r2.ToString());
var n0 = B8110PublicVentilationCatalog.ResolveHeatRecovery(UsageProfileGroup.NonResidential, "PLATE_NO_MOISTURE", "BEFORE_2016");
var n1 = B8110PublicVentilationCatalog.ResolveHeatRecovery(UsageProfileGroup.NonResidential, "PLATE_NO_MOISTURE", "2016_2017");
var n2 = B8110PublicVentilationCatalog.ResolveHeatRecovery(UsageProfileGroup.NonResidential, "PLATE_NO_MOISTURE", "2018_PLUS");
Check(Near(n0.TemperatureEfficiency, 0.50) && Near(n1.TemperatureEfficiency, 0.67) && Near(n2.TemperatureEfficiency, 0.73), "nonres HR period", $"{n0.TemperatureEfficiency}/{n1.TemperatureEfficiency}/{n2.TemperatureEfficiency}");
var nr = B8110PublicVentilationCatalog.ResolveHeatRecovery(UsageProfileGroup.NonResidential, "ROTARY_WITH_SORPTION", "2018_PLUS");
Check(Near(nr.TemperatureEfficiency, 0.73) && Near(nr.MoistureEfficiency ?? -1, 0.65), "nonres sorption moisture", nr.ToString());
var ewtR = B8110PublicVentilationCatalog.ResolveGroundHeatExchanger(UsageProfileGroup.Residential, "QUALIFYING_AIR_OR_BRINE");
var ewtN = B8110PublicVentilationCatalog.ResolveGroundHeatExchanger(UsageProfileGroup.NonResidential, "QUALIFYING_AIR_OR_BRINE");
Check(Near(ewtR.HeatingTemperatureChangeRatio, 0.15) && Near(ewtR.CoolingTemperatureChangeRatio, 0.0), "residential EWT", ewtR.ToString());
Check(Near(ewtN.HeatingTemperatureChangeRatio, 0.15) && Near(ewtN.CoolingTemperatureChangeRatio, -0.15), "nonres EWT", ewtN.ToString());

var heating = EawStandardControlCatalog.ForComponent("eaw.system.presets").Single(x => x.InputSlot == 1);
var expressions = heating.Items?.Select(x => x.Expression).ToArray() ?? Array.Empty<string>();
Check(expressions.Any(x => x.Contains("DISTRICT_HEATING", StringComparison.Ordinal)) &&
      expressions.All(x => !x.Contains("AUTO_STANDARD", StringComparison.OrdinalIgnoreCase) && !x.Contains("Efh", StringComparison.OrdinalIgnoreCase) && !x.Contains("Mfh", StringComparison.OrdinalIgnoreCase) && !x.Contains("WorstCase", StringComparison.OrdinalIgnoreCase) && !x.Contains("Pv", StringComparison.OrdinalIgnoreCase)),
    "public heating resources", string.Join(",", expressions));

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 6.2 GRASSHOPPER PUBLIC CONTRACT / RESOURCE REBASELINE TESTS FAILED: {failures.Count}");
    foreach (var f in failures) Console.Error.WriteLine(f);
    return 1;
}

Console.WriteLine("PHASE 6.2 GRASSHOPPER PUBLIC CONTRACT / RESOURCE REBASELINE TESTS PASS");
Console.WriteLine("Canonical components: 51; public production contract pruned; material-layer producer present.");
Console.WriteLine("Window Table 15 + H05, Table 21 source-backed shading, HR Tables 7/9 and EWT Tables 8/10: PASS.");
return 0;
