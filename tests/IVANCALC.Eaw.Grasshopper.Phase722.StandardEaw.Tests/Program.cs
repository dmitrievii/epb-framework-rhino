using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

var failures = new List<string>();
EawRhinoUnitContext.SetTestOverride(0.001, "Millimeters");

var location = Solve<EawLocationGoo>(new EawProjectLocationComponent(), new GH_TestDataAccess()
    .WithInput(0, "Schladming").WithInput(1, 67612).WithInput(2, 750.0).WithInput(3, "Site"));
var metadata = Solve<EawProjectMetadataGoo>(new EawProjectMetadataComponent(), new GH_TestDataAccess().WithInput(0, "Phase 7.22 Standard EAW"));

RunSingle("OFFICE", H5058BuildingUseKind.Office);
RunSingle("EDUCATION", H5058BuildingUseKind.Education);
RunSingle("RESTAURANT", H5058BuildingUseKind.Restaurant);
RunMixed();

EawRhinoUnitContext.SetTestOverride(null);
if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 7.22 STANDARD EAW / MIXED-USE TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}
Console.WriteLine("PHASE 7.22 STANDARD EAW / MIXED-USE PASS: 32 checks");
return 0;

void RunSingle(string profileId, H5058BuildingUseKind expectedUse)
{
    var zone = CreateZone(profileId, $"{profileId}-ZONE", cooled: true, floorM2: 120.0, volumeM3: 360.0);
    var surface = CreateSurface(zone, $"{profileId}-WALL", 80.0);
    var building = Solve<EawBuildingGoo>(new EawGeometryBuildingComponent(), new GH_TestDataAccess()
        .WithInput(0, new object[] { zone }).WithInput(1, new object[] { surface })
        .WithInput(2, Array.Empty<object>()).WithInput(3, Array.Empty<object>()));
    var systems = Solve<EawBuildingSystemsGoo>(new EawSystemPresetsComponent(), new GH_TestDataAccess()
        .WithInput(0, new object[] { zone })
        .WithInput(1, "DISTRICT_HEATING")
        .WithInput(2, "AIR_COOLED_ROOM_COMPRESSION")
        .WithInput(3, "NATURAL")
        .WithInput(5, "Automatic"));
    Check(systems.Value.Cooling.Count == 1, $"{profileId} cooling count", systems.Value.Summary);
    Check(systems.Value.Cooling.Single().Data?.CoreDefinition.BuildingUse == expectedUse,
        $"{profileId} H5058 use mapping", systems.Value.Cooling.Single().Summary);
    var model = Solve<EawModelGoo>(new EawProjectModelComponent(), new GH_TestDataAccess()
        .WithInput(0, location).WithInput(1, building).WithInput(2, systems).WithInput(3, metadata));
    Check(model.Value.RegulatoryPartitions.Count == 1, $"{profileId} single regulatory partition", model.Value.Summary);
    Check(!model.Value.AuthoringDiagnostics.Any(x => x.Code == "EAW-GH-MODEL-001"), $"{profileId} no legacy usage-group rejection", Diagnostics(model.Value.AuthoringDiagnostics));
    EnergyAssessmentWorker.ClearCache();
    var result = Solve<EawResultGoo>(new EawCalculateCompleteComponent(), new GH_TestDataAccess().WithInput(0, model.Value).WithInput(1, true));
    var diagnostics = result.Value.Data?.Diagnostics ?? Array.Empty<EawDiagnosticEntry>();
    Check(result.Value.Data is not null, $"{profileId} result payload", result.Value.Summary);
    Check(!diagnostics.Any(x => x.Code == "EAW-GH-CALC-500"), $"{profileId} no EAW-GH-CALC-500", Diagnostics(diagnostics));
    Check(result.Value.Data?.Status != "Failed", $"{profileId} calculation not failed", result.Value.Summary + " | " + Diagnostics(diagnostics));
    Check(result.Value.Data?.Scenarios.Count == 6, $"{profileId} six H5050 scenarios", $"count={result.Value.Data?.Scenarios.Count}; {Diagnostics(diagnostics)}");
}

void RunMixed()
{
    var residential = CreateZone("WG_1_2", "RES-ZONE", cooled: false, floorM2: 100.0, volumeM3: 300.0);
    var office = CreateZone("OFFICE", "NWG-ZONE", cooled: true, floorM2: 150.0, volumeM3: 450.0);
    var s1 = CreateSurface(residential, "RES-WALL", 70.0);
    var s2 = CreateSurface(office, "NWG-WALL", 90.0);
    var building = Solve<EawBuildingGoo>(new EawGeometryBuildingComponent(), new GH_TestDataAccess()
        .WithInput(0, new object[] { residential, office }).WithInput(1, new object[] { s1, s2 })
        .WithInput(2, Array.Empty<object>()).WithInput(3, Array.Empty<object>()));
    var systems = Solve<EawBuildingSystemsGoo>(new EawSystemPresetsComponent(), new GH_TestDataAccess()
        .WithInput(0, new object[] { residential, office })
        .WithInput(1, "DISTRICT_HEATING")
        .WithInput(2, "AIR_COOLED_ROOM_COMPRESSION")
        .WithInput(3, "NATURAL")
        .WithInput(5, "Automatic"));
    Check(systems.Value.Heating.Count == 2, "Mixed heating partition count", systems.Value.Summary);
    Check(systems.Value.Cooling.Count == 1 && systems.Value.Cooling.Single().Data?.CoreDefinition.BuildingUse == H5058BuildingUseKind.Office,
        "Mixed cooling only NWG/Office", systems.Value.Summary + " | " + string.Join(";", systems.Value.Cooling.Select(x => x.Summary)));
    var model = Solve<EawModelGoo>(new EawProjectModelComponent(), new GH_TestDataAccess()
        .WithInput(0, location).WithInput(1, building).WithInput(2, systems).WithInput(3, metadata));
    Check(model.Value.IsMixedUse, "Mixed model flag", model.Value.Summary);
    Check(model.Value.RegulatoryPartitions.Count == 2, "Mixed regulatory partition count", string.Join(" | ", model.Value.RegulatoryPartitions.Select(x => $"{x.PartitionId}:{x.BuildingCategory}:{string.Join(',', x.ZoneIds)}")));
    Check(model.Value.RegulatoryPartitions.Any(x => x.PartitionId == "AT2025-RES") && model.Value.RegulatoryPartitions.Any(x => x.PartitionId == "AT2025-NWG"),
        "Mixed stable partition IDs", string.Join(" | ", model.Value.RegulatoryPartitions.Select(x => x.PartitionId)));
    Check(!model.Value.AuthoringDiagnostics.Any(x => x.Code == "EAW-GH-MODEL-001"), "Mixed no global usage-group rejection", Diagnostics(model.Value.AuthoringDiagnostics));
    EnergyAssessmentWorker.ClearCache();
    var result = Solve<EawResultGoo>(new EawCalculateCompleteComponent(), new GH_TestDataAccess().WithInput(0, model.Value).WithInput(1, true));
    var diagnostics = result.Value.Data?.Diagnostics ?? Array.Empty<EawDiagnosticEntry>();
    Check(result.Value.Data is not null, "Mixed result payload", result.Value.Summary);
    Check(!diagnostics.Any(x => x.Code == "EAW-GH-CALC-500"), "Mixed no EAW-GH-CALC-500", Diagnostics(diagnostics));
    Check(result.Value.Data?.Status != "Failed", "Mixed calculation not failed", result.Value.Summary + " | " + Diagnostics(diagnostics));
    Check(result.Value.Data?.BuildingCategory == "Mixed", "Mixed result category", result.Value.Data?.BuildingCategory ?? "null");
    Check(result.Value.Data?.Scenarios.Count == 6, "Mixed six scenarios", $"count={result.Value.Data?.Scenarios.Count}; {Diagnostics(diagnostics)}");
    Check(result.Value.Data?.Scenarios.All(x => x.RegulatoryPartitions.Count == 2) == true,
        "Mixed scenario partition evidence", string.Join(" | ", result.Value.Data?.Scenarios.Select(x => $"{x.ScenarioId}:{x.RegulatoryPartitions.Count}") ?? Array.Empty<string>()));
    Check(Math.Abs((result.Value.Data?.Scenarios.FirstOrDefault()?.GrossFloorAreaSquareMetres ?? 0.0) - 250.0) < 1e-6,
        "Mixed GFA additive aggregation", result.Value.Data?.Scenarios.FirstOrDefault()?.GrossFloorAreaSquareMetres.ToString("0.###") ?? "null");
}

EawZoneGoo CreateZone(string profileId, string id, bool cooled, double floorM2, double volumeM3)
{
    var use = Solve<EawZoneUseGoo>(new EawProfileZoneUseComponent(), new GH_TestDataAccess().WithInput(0, profileId));
    return Solve<EawZoneGoo>(new EawGeometryZoneComponent(), new GH_TestDataAccess()
        .WithInput(0, new object[] { new ZoneGeometryProxy(floorM2 * 1_000_000.0, volumeM3 * 1_000_000_000.0, floorM2 * 2.5 * 1_000_000.0, 1, id) })
        .WithInput(1, id).WithInput(2, use).WithInput(3, true).WithInput(4, true).WithInput(5, cooled).WithInput(6, "Medium"));
}

EawOpaqueSurfaceGoo CreateSurface(EawZoneGoo zone, string id, double areaM2)
{
    var layer = EawMaterialLayerLibrary.CreateDeclared($"L-{id}", "Concrete", 0.20, 2.0, 2400, 1000, "Phase722");
    var construction = Solve<EawOpaqueConstructionGoo>(new EawGeometryOpaqueConstructionComponent(), new GH_TestDataAccess()
        .WithInput(0, $"C-{id}").WithInput(1, "Wall").WithInput(2, new object[] { new EawMaterialLayerGoo(layer) })
        .WithInput(3, 0.25).WithInput(4, "AUTO").WithInput(5, "INTERMEDIATE"));
    return Solve<EawOpaqueSurfaceGoo>(new EawGeometryOpaqueSurfaceComponent(), new GH_TestDataAccess()
        .WithInput(0, new SurfaceGeometryProxy(areaM2 * 1_000_000.0, 0, -1, 0, id))
        .WithInput(1, zone).WithInput(2, construction).WithInput(3, "OutdoorAir"));
}

T Solve<T>(GH_Component component, GH_TestDataAccess data) where T : class
{
    component.TestSolve(data);
    if (!data.Data.TryGetValue(0, out var raw) || raw is not T typed)
        throw new InvalidOperationException($"{component.Name} did not emit {typeof(T).Name}. Data: {string.Join(", ", data.Data.Select(x => $"{x.Key}:{x.Value?.GetType().Name ?? "null"}"))}");
    return typed;
}
void Check(bool condition, string name, string detail) { if (!condition) failures.Add($"FAIL {name}: {detail}"); }
string Diagnostics(IEnumerable<EawDiagnosticEntry> entries) => string.Join(" | ", entries.Select(x => $"{x.Severity}:{x.Code}:{x.Message}"));
sealed record ZoneGeometryProxy(double GrossFloorAreaDocumentUnitsSquared, double VolumeDocumentUnitsCubed, double BoundaryAreaDocumentUnitsSquared, int ConditionedStoreys, string GeometrySignature) : IEawZoneGeometryProxy;
sealed record SurfaceGeometryProxy(double AreaDocumentUnitsSquared, double NormalX, double NormalY, double NormalZ, string GeometrySignature) : IEawSurfaceGeometryProxy;
