using IVANCALC.Eaw.Grasshopper.Contracts;

var catalog = GrasshopperContractCatalog.LoadFrozenV1();
var validation = catalog.Validate();
if (!validation.IsValid)
{
    foreach (var issue in validation.Issues)
        Console.Error.WriteLine($"FAIL {issue.Code}: {issue.Message}");
    return 1;
}

var components = catalog.Components.Components;
var publicCount = components.Count(x => !x.Advanced && x.PanelId != "08");
var advancedCount = components.Count(x => x.Advanced);
var auditCount = components.Count(x => x.PanelId == "08");
Console.WriteLine("PHASE 4.1 CLEAN GRASSHOPPER CONTRACT TESTS PASS");
Console.WriteLine($"Components: {components.Count} (public {publicCount}, advanced {advancedCount}, audit {auditCount})");
Console.WriteLine($"Typed Goo: {catalog.Goo.GooTypes.Count}");
Console.WriteLine($"Enums: {catalog.Enums.Enums.Count}");
Console.WriteLine($"Legacy support: {catalog.CleanRuntimePolicy.LegacyComponentSupport}; reserved legacy GUIDs: {catalog.CleanRuntimePolicy.LegacyGuidReservationCount}");
return 0;
