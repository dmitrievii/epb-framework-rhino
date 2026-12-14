using System.Reflection;
using System.Drawing;
using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Contracts;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

var failures = new List<string>();
var catalog = GrasshopperContractCatalog.LoadFrozenV1();
var validation = catalog.Validate();
Check(validation.IsValid, "Frozen contract validation", string.Join(" | ", validation.Issues.Select(x => $"{x.Code}:{x.Message}")));

var componentAssembly = typeof(EawContractComponent).Assembly;
var components = EawCanonicalComponentRegistry.ComponentTypes;
Check(components.Count == 51, "Canonical component count", $"Expected 51, got {components.Count}.");
Check(EawGrasshopperRuntimeInfo.LegacyComponentCount == 0, "Legacy component count", "Clean runtime must expose zero legacy components.");

foreach (var contract in catalog.Components.Components)
{
    if (!components.TryGetValue(contract.ContractId, out var type))
    {
        Fail("Component registry", $"Missing {contract.ContractId}.");
        continue;
    }
    var component = (GH_Component?)Activator.CreateInstance(type);
    if (component is null)
    {
        Fail("Component instantiation", $"Cannot instantiate {contract.ContractId}.");
        continue;
    }
    Check(component.ComponentGuid == Guid.Parse(contract.ComponentGuid), $"GUID {contract.ContractId}", $"Expected {contract.ComponentGuid}, got {component.ComponentGuid}.");
    Check(component.Name == contract.Name && component.NickName == contract.Nickname, $"Identity {contract.ContractId}", "Name or nickname mismatch.");
    Check(component.Category == contract.Category && component.SubCategory == contract.Subcategory, $"Palette {contract.ContractId}", $"Expected {contract.Category}/{contract.Subcategory}, got {component.Category}/{component.SubCategory}.");
    Check(component.InputParams.Count == contract.Inputs.Count, $"Input count {contract.ContractId}", $"Expected {contract.Inputs.Count}, got {component.InputParams.Count}.");
    Check(component.OutputParams.Count == contract.Outputs.Count, $"Output count {contract.ContractId}", $"Expected {contract.Outputs.Count}, got {component.OutputParams.Count}.");
    for (var i = 0; i < Math.Min(component.InputParams.Count, contract.Inputs.Count); i++)
    {
        var actual = component.InputParams[i];
        var expected = contract.Inputs[i];
        Check(actual.Name == expected.Name && actual.NickName == expected.Nickname, $"Input slot {contract.ContractId}/{i}", "Name or nickname mismatch.");
        Check(actual.Access == Access(expected.Access), $"Input access {contract.ContractId}/{i}", $"Expected {expected.Access}, got {actual.Access}.");
        Check(actual.Optional == !expected.Required, $"Input optionality {contract.ContractId}/{i}", $"Expected Optional={!expected.Required}, got {actual.Optional}.");
    }
    for (var i = 0; i < Math.Min(component.OutputParams.Count, contract.Outputs.Count); i++)
    {
        var actual = component.OutputParams[i];
        var expected = contract.Outputs[i];
        Check(actual.Name == expected.Name && actual.NickName == expected.Nickname, $"Output slot {contract.ContractId}/{i}", "Name or nickname mismatch.");
        Check(actual.Access == Access(expected.Access), $"Output access {contract.ContractId}/{i}", $"Expected {expected.Access}, got {actual.Access}.");
    }
    var data = new GH_TestDataAccess();
    component.TestSolve(data);
    var diagnosticsSlot = contract.Outputs.ToList().FindIndex(x => x.GooTypeId == "eaw.gh.diagnostics");
    Check(diagnosticsSlot >= 0 && data.Data.TryGetValue(diagnosticsSlot, out var diagnostics) && diagnostics is EawDiagnosticsGoo,
        $"Shell diagnostics {contract.ContractId}", "Component did not emit typed Phase 4.1 diagnostics.");
}

foreach (var contract in catalog.Goo.GooTypes)
{
    var gooType = componentAssembly.GetType($"IVANCALC.Eaw.Grasshopper.Goo.{contract.ClrType}Goo");
    var paramType = componentAssembly.GetType($"IVANCALC.Eaw.Grasshopper.Parameters.{contract.ClrType}Param");
    Check(gooType is not null, $"Goo class {contract.TypeId}", "Missing generated typed Goo class.");
    Check(paramType is not null, $"Param class {contract.TypeId}", "Missing generated typed Param class.");
    if (paramType is not null)
    {
        var param = Activator.CreateInstance(paramType);
        var guid = (Guid?)paramType.GetProperty("ComponentGuid")?.GetValue(param);
        Check(guid == Guid.Parse(contract.ParameterGuid), $"Param GUID {contract.TypeId}", $"Expected {contract.ParameterGuid}, got {guid}.");
        var exposure = (GH_Exposure?)paramType.GetProperty("Exposure")?.GetValue(param);
        Check(exposure == GH_Exposure.hidden, $"Param hidden {contract.TypeId}", $"Expected hidden exposure, got {exposure}.");
    }
}

foreach (var enumContract in catalog.Enums.Enums)
{
    var enumType = componentAssembly.GetType($"IVANCALC.Eaw.Grasshopper.Enums.{enumContract.EnumId}");
    Check(enumType?.IsEnum == true, $"Enum class {enumContract.EnumId}", "Missing generated enum.");
    if (enumType?.IsEnum == true)
    {
        foreach (var value in enumContract.Values)
        {
            var parsed = Enum.Parse(enumType, value.Name);
            Check(Convert.ToInt32(parsed) == value.Ordinal, $"Enum ordinal {enumContract.EnumId}.{value.Name}", "Ordinal mismatch.");
        }
    }
}

RunSerializationTests();

var oldTypeNames = new[]
{
    "EawCalculateComponent", "EawDhwRecoverableComponent", "EawHeatingDhwComponent", "EawLightingComponent",
    "EawLinearBridgeComponent", "EawLocationComponent", "EawOpaqueElementComponent", "EawOpaqueTableComponent",
    "EawPointBridgeComponent", "EawProjectComponent", "EawReportComponent", "EawThermalBridgeComponent",
    "EawVentilationComponent", "EawWindowComponent", "EawWindowTableComponent", "EawZoneComponent"
};
foreach (var oldName in oldTypeNames)
    Check(componentAssembly.GetTypes().All(x => x.Name != oldName), $"No legacy type {oldName}", "Legacy component class remains in the clean runtime.");

var coolingContracts = catalog.Components.Components.Where(x => x.ContractId.Contains("cooling", StringComparison.Ordinal)).ToArray();
Check(coolingContracts.All(x => x.Subcategory is "04 Systems" or "04 Systems Advanced"), "Cooling palette isolation", "An H 5058 component is still grouped under ventilation.");

// Phase 6 UX authoring restoration: controls and workflow generator.
var n50 = EawStandardControlCatalog.ForComponent("eaw.profile.ventilation").Single(x => x.InputSlot == 2);
Check(n50.Kind == EawStandardControlKind.NumberSlider && Math.Abs(n50.Minimum!.Value - 0.6) < 1e-12 && Math.Abs(n50.Maximum!.Value - 1.5) < 1e-12 && Math.Abs(n50.Value!.Value - 1.0) < 1e-12,
    "n50 standard slider", $"Expected 0.6..1.5 default 1.0, got {n50.Minimum}..{n50.Maximum} default {n50.Value}.");

Check(catalog.Components.Components.All(x => x.ContractId != "eaw.project.use-profile"),
    "Use Profile component removed", "Redundant Use Profile contract remains registered.");

var heatingPresets = EawStandardControlCatalog.ForComponent("eaw.system.presets").Single(x => x.InputSlot == 1);
Check(heatingPresets.Items?.Any(x => x.Expression.Contains("AUTO_STANDARD", StringComparison.Ordinal)) == false &&
      heatingPresets.Items.Any(x => x.Expression.Contains("NONE", StringComparison.Ordinal)) &&
      heatingPresets.Items.Any(x => x.Expression.Contains("DIRECT_ELECTRIC", StringComparison.Ordinal)) &&
      heatingPresets.Items.Any(x => x.Expression.Contains("AIR_WATER_HEAT_PUMP", StringComparison.Ordinal)) &&
      heatingPresets.Items.Any(x => x.Expression.Contains("GROUNDWATER_HEAT_PUMP", StringComparison.Ordinal)) &&
      heatingPresets.Items.Any(x => x.Expression.Contains("GAS_CONDENSING_BOILER", StringComparison.Ordinal)) &&
      heatingPresets.Items.Any(x => x.Expression.Contains("OIL_CONDENSING_BOILER", StringComparison.Ordinal)) &&
      heatingPresets.Items.Any(x => x.Expression.Contains("PELLET_BOILER", StringComparison.Ordinal)) &&
      heatingPresets.Items.All(x => !x.Expression.Contains("Efh", StringComparison.OrdinalIgnoreCase) &&
                                    !x.Expression.Contains("Mfh", StringComparison.OrdinalIgnoreCase) &&
                                    !x.Expression.Contains("WorstCase", StringComparison.OrdinalIgnoreCase) &&
                                    !x.Expression.Contains("PvDirect", StringComparison.OrdinalIgnoreCase) &&
                                    !x.Expression.Contains("HYDROGEN_FUEL_CELL", StringComparison.OrdinalIgnoreCase)),
    "Heating preset Value List", "Expected source-executable generic production generators only; H 5056-2 family fixture IDs and currently source-open fuel-cell routes must not be presented as working Standard resources.");

var windowThermalTypes = EawStandardControlCatalog.ForComponent("eaw.geometry.window-construction").Single(x => x.InputSlot == 1);
var windowSolarTypes = EawStandardControlCatalog.ForComponent("eaw.geometry.window-construction").Single(x => x.InputSlot == 15);
Check(windowThermalTypes.Items?.Select(x => x.Expression).SequenceEqual(new[] { "\"SINGLE\"", "\"DOUBLE\"", "\"TRIPLE\"" }) == true &&
      windowSolarTypes.Items?.Any(x => x.Expression == "\"B01\"") == true && windowSolarTypes.Items.Any(x => x.Expression == "\"CUSTOM\""),
    "Window thermal/solar Value Lists", "Expected ISO10077 thermal selector plus independent B8110 solar glazing selector.");

var solarProtection = EawStandardControlCatalog.ForComponent("eaw.geometry.solar-protection").Single(x => x.InputSlot == 1);
Check(solarProtection.Items?.Any(x => x.Expression.Contains("INTERNAL_TEXTILE_CLASS1", StringComparison.Ordinal)) == true &&
      solarProtection.Items.Any(x => x.Expression.Contains("CUSTOM", StringComparison.Ordinal)),
    "Solar-protection Value List", "Expected source-backed internal defaults plus explicit custom routes.");

var hrTypes = EawStandardControlCatalog.ForComponent("eaw.profile.ventilation").Single(x => x.InputSlot == 4);
var hrPeriod = EawStandardControlCatalog.ForComponent("eaw.profile.ventilation").Single(x => x.InputSlot == 5);
var ewtTypes = EawStandardControlCatalog.ForComponent("eaw.profile.ventilation").Single(x => x.InputSlot == 11);
Check(hrTypes.Items?.Any(x => x.Expression.Contains("ROTARY_WITH_SORPTION", StringComparison.Ordinal)) == true &&
      hrPeriod.Items?.Any(x => x.Expression.Contains("2018_PLUS", StringComparison.Ordinal)) == true &&
      ewtTypes.Items?.Any(x => x.Expression.Contains("QUALIFYING_AIR_OR_BRINE", StringComparison.Ordinal)) == true,
    "Ventilation normative resource lists", "Expected HR type/period and EWT source-backed selectors.");

var opaqueSurfaceControls = EawStandardControlCatalog.ForComponent("eaw.geometry.opaque-surface");
Check(opaqueSurfaceControls.All(x => x.InputSlot != 6),
    "Opaque-surface frozen control shape", "Frozen opaque-surface contract has no legacy slot-6 solar-source selector.");

var heatingDistribution = EawStandardControlCatalog.ForComponent("eaw.system.advanced.heating-distribution").Single(x => x.InputSlot == 0);
Check(heatingDistribution.Items?.Any(x => x.Expression.Contains("CENTRAL_TWO_PIPE", StringComparison.Ordinal)) == true &&
      heatingDistribution.Items.Any(x => x.Expression.Contains("DECENTRALIZED", StringComparison.Ordinal)),
    "Heating-distribution Value List", "Expected source-backed heating distribution identifiers.");

var coolingEmission = EawStandardControlCatalog.ForComponent("eaw.system.advanced.cooling-system").Single(x => x.InputSlot == 1);
Check(coolingEmission.Items?.Any(x => x.Expression.Contains("DIRECT_EXPANSION", StringComparison.Ordinal)) == true &&
      coolingEmission.Items.Any(x => x.Expression.Contains("ACTIVATED_SLAB", StringComparison.Ordinal)),
    "Cooling-emission Value List", "Expected source-backed H 5058 emission identifiers.");

var exactAirflow = EawStandardControlCatalog.ForComponent("eaw.profile.lighting").Single(x => x.InputSlot == 11);
Check(exactAirflow.Kind == EawStandardControlKind.ValueList && exactAirflow.Items?.Select(x => x.Expression).SequenceEqual(new[] { "0.20", "0.30", "0.50", "1.00" }) == true,
    "Lighting Table-11 airflow Value List", "Expected exact nodes 0.20/0.30/0.50/1.00.");

var gasGap = EawStandardControlCatalog.ForComponent("eaw.geometry.window-construction").Single(x => x.InputSlot == 3);
var frameFraction = EawStandardControlCatalog.ForComponent("eaw.geometry.window-construction").Single(x => x.InputSlot == 8);
var glazing = EawStandardControlCatalog.ForComponent("eaw.geometry.window-construction").Single(x => x.InputSlot == 17);
Check(gasGap.Kind == EawStandardControlKind.ValueList && gasGap.Items?.Select(x => x.Expression).SequenceEqual(new[] { "6", "8", "12", "16", "20" }) == true &&
      frameFraction.Kind == EawStandardControlKind.ValueList && frameFraction.Items?.Select(x => x.Expression).SequenceEqual(new[] { "20", "30" }) == true &&
      glazing.Kind == EawStandardControlKind.NumberSlider && glazing.Minimum == 0 && glazing.Maximum == 1 && Math.Abs(glazing.Value!.Value - 0.7) < 1e-12,
    "Window exact-node controls", "Expected gas-gap exact nodes, Annex-H 20/30% frame fraction and solar fg slider.");

var runToggle = EawStandardControlCatalog.ForComponent("eaw.calculate.complete").Single(x => x.InputSlot == 1);
Check(runToggle.Kind == EawStandardControlKind.BooleanToggle && runToggle.BooleanValue == true,
    "Complete Calculation Run toggle", "Repair6 default is true as requested.");

var windowContract = EawContractRuntime.Component("eaw.geometry.window-construction");
var optionalG = windowContract.Inputs.Single(x => x.Slot == 16);
Check(EawStandardControlCatalog.ForInput(windowContract.ContractId, optionalG) is null,
    "Optional-null control suppression", "g-Value Override is optional/null and must not receive an invented automatic value.");

var workflow = new EawCreateWorkflowComponent();
Check(workflow.Exposure == GH_Exposure.primary && workflow.SubCategory == "00 Workflow",
    "Create Workflow visible", $"Exposure={workflow.Exposure}; subcategory={workflow.SubCategory}.");
var workflowDocument = new GH_Document();
var atDef=EawWorkflowBuilder.Resolve("AT2025_ENERGIEAUSWEIS");
var workflowCount = EawWorkflowBuilder.Create(atDef, workflowDocument, new PointF(0, 0));
Check(workflowCount == atDef.Nodes.Count && workflowDocument.Objects.Count == atDef.Nodes.Count,
    "Create Workflow object count", $"Expected {atDef.Nodes.Count}, got {workflowDocument.Objects.Count}.");
var completeWorkflow = workflowDocument.Objects.Single(x => x is EawCalculateCompleteComponent) as EawCalculateCompleteComponent;
var modelWorkflow = workflowDocument.Objects.Single(x => x is EpbModelComponent) as EpbModelComponent;
Check(completeWorkflow is not null && modelWorkflow is not null && completeWorkflow.Params.Input.Single(x=>x.Name=="Model").Sources.Count == 1 &&
      ReferenceEquals(completeWorkflow.Params.Input.Single(x=>x.Name=="Model").Sources[0], modelWorkflow.Params.Output.Single(x=>x.Name=="EPB Model")),
    "Create Workflow wiring", "Canonical EPB Model must feed Calculate Model input.");
Check(!workflowDocument.Objects.OfType<EawProjectModelComponent>().Any() && !workflowDocument.Objects.OfType<EawProjectLocationComponent>().Any(),
    "Create Workflow excludes retired project compatibility components", "Deprecated component found in task graph.");
var viewerWorkflow = workflowDocument.Objects.Single(x => x is Energy3DViewerComponent) as Energy3DViewerComponent;
Check(viewerWorkflow is not null && viewerWorkflow.Params.Input.Count==17 && viewerWorkflow.Params.Input[0].Sources.Count==1 && viewerWorkflow.Params.Input[1].Sources.Count==1 && !viewerWorkflow.Params.Input.Any(x=>x.Name=="View Settings"),
    "Create Workflow 3D viewer wiring", "Viewer must receive Building Model and Result directly; visualization settings are integrated on the Viewer.");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 4.1 GRASSHOPPER RUNTIME TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

var marker = new
{
    release = EawGrasshopperRuntimeInfo.Release,
    status = "PASS_STUB_COMPILED_RUNTIME_SKELETON",
    components = components.Count,
    typedGoo = catalog.Goo.GooTypes.Count,
    enums = catalog.Enums.Enums.Count,
    legacyComponents = 0,
    serialization = catalog.Serialization.Format,
    fingerprint = EawGrasshopperRuntimeInfo.CoreContractFingerprint,
    windowsRhinoRuntimeGate = "NOT_RUN_IN_LINUX_ENVIRONMENT"
};
var artifactDir = FindRepositoryDirectory("artifacts");
var outputDir = Path.Combine(artifactDir, "phase4.1-clean-grasshopper-runtime");
Directory.CreateDirectory(outputDir);
File.WriteAllText(Path.Combine(outputDir, "FORMAL_PHASE4_1_CLEAN_GRASSHOPPER_RUNTIME_PASS.json"), JsonSerializer.Serialize(marker, new JsonSerializerOptions { WriteIndented = true }));

Console.WriteLine("PHASE 4.1 GRASSHOPPER RUNTIME TESTS PASS");
Console.WriteLine($"Components: {components.Count}; typed Goo/Param: {catalog.Goo.GooTypes.Count}; enums: {catalog.Enums.Enums.Count}; legacy: 0");
Console.WriteLine($"Serialization: {catalog.Serialization.Format}; fingerprint: {EawGrasshopperRuntimeInfo.CoreContractFingerprint}");
return 0;

void RunSerializationTests()
{
    var value = new EawProjectMetadata("roundtrip", "value-fingerprint", false);
    var source = new EawProjectMetadataGoo(value);
    var chunk = new GH_Chunk();
    Check(source.Write(chunk), "Persistent Goo write", "Project metadata Goo did not serialize.");
    var target = new EawProjectMetadataGoo();
    Check(target.Read(chunk), "Persistent Goo read", target.IsValidWhyNot);
    Check(target.IsValid && target.Value.Summary == value.Summary && target.Value.ValueFingerprint == value.ValueFingerprint,
        "Persistent Goo roundtrip", "Roundtrip value mismatch.");

    var resultSource = new EawResultGoo(new EawResult("result", "value-fingerprint", false));
    var resultChunk = new GH_Chunk();
    Check(resultSource.Write(resultChunk), "Persistent result Goo write", "Phase 4.4 result Goo did not serialize.");
    var resultTarget = new EawResultGoo();
    Check(resultTarget.Read(resultChunk) && resultTarget.Value.Summary == "result" && resultTarget.Value.ValueFingerprint == "value-fingerprint",
        "Persistent result Goo roundtrip", resultTarget.IsValidWhyNot);

    var mismatchChunk = new GH_Chunk();
    source.Write(mismatchChunk);
    var root = mismatchChunk.FindChunk(EawGrasshopperRuntimeInfo.RootChunk) as GH_Chunk;
    root?.SetString("core_contract_fingerprint", new string('0', 64));
    var mismatch = new EawProjectMetadataGoo();
    Check(!mismatch.Read(mismatchChunk) && !mismatch.IsValid && mismatch.IsValidWhyNot.Contains("EAW-GH-SER-003", StringComparison.Ordinal),
        "Fingerprint fail-closed", "Fingerprint mismatch did not block the typed value.");
}

GH_ParamAccess Access(string access) => access switch
{
    "Item" => GH_ParamAccess.item,
    "List" => GH_ParamAccess.list,
    "Tree" => GH_ParamAccess.tree,
    _ => throw new ArgumentOutOfRangeException(nameof(access)),
};

void Check(bool condition, string name, string detail)
{
    if (!condition) Fail(name, detail);
}
void Fail(string name, string detail) => failures.Add($"FAIL {name}: {detail}");

string FindRepositoryDirectory(string relative)
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
            return Path.Combine(directory.FullName, relative);
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("Repository root not found.");
}
