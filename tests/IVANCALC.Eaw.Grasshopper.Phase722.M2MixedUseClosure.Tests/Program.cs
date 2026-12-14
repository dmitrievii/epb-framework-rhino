using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

var failures = new List<string>();
var checks = 0;
EawRhinoUnitContext.SetTestOverride(0.001, "Millimeters");

var location = Solve<EawLocationGoo>(new EawProjectLocationComponent(), new GH_TestDataAccess()
    .WithInput(0, "Schladming").WithInput(1, 67612).WithInput(2, 750.0).WithInput(3, "Site"));
var metadata = Solve<EawProjectMetadataGoo>(new EawProjectMetadataComponent(), new GH_TestDataAccess().WithInput(0, "M2 Closure 1 Mixed Use"));

RunSameRegulatoryGroupMixed();
RunThreeUseCrossRegulatoryMixed();
RunPermutationInvariant();
RunUseChangeIsolation();

EawRhinoUnitContext.SetTestOverride(null);
if (failures.Count > 0)
{
    Console.Error.WriteLine($"M2 CLOSURE 1 MIXED-USE OWNERSHIP / AGGREGATION FAILED: {failures.Count}/{checks}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}
Console.WriteLine($"M2 CLOSURE 1 MIXED-USE OWNERSHIP / AGGREGATION PASS: {checks} checks");
return 0;

void RunSameRegulatoryGroupMixed()
{
    var model = BuildModel(new[]
    {
        ("ZA", "OFFICE", true, 120.0, 360.0),
        ("ZB", "EDUCATION", true, 180.0, 540.0),
    });
    var za = ZoneId(model, "ZA");
    var zb = ZoneId(model, "ZB");
    Check(model.IsMixedUse, "same-group model is physical mixed-use", model.Summary);
    Check(!model.IsMixedRegulatoryUse, "same-group model is not regulatory mixed-use", model.Summary);
    Check(model.RegulatoryPartitions.Count == 1 && model.RegulatoryPartitions.Single().PartitionId == "AT2025-NWG", "same-group one NWG regulatory partition", PartitionSummary(model));
    Check(model.UseOwnershipByZoneId.Count == 2, "same-group exact ZoneId use ownership count", OwnershipSummary(model));
    Check(model.UseOwnershipByZoneId[za].UsageProfileId == "OFFICE" && model.UseOwnershipByZoneId[zb].UsageProfileId == "EDUCATION", "same-group profiles preserved by ZoneId", OwnershipSummary(model));
    Check(model.RegulatoryPartitions.Single().UsageProfileIdByZoneId[za] == "OFFICE" && model.RegulatoryPartitions.Single().UsageProfileIdByZoneId[zb] == "EDUCATION", "partition evidence preserves per-zone profiles", PartitionSummary(model));
    Check(model.Systems?.Ventilation.Count == 2, "different Use profiles receive independent ventilation preset owners", string.Join(" | ", model.Systems?.Ventilation.Select(x => x.Summary) ?? Array.Empty<string>()));
    Check(model.Systems?.Ventilation.SelectMany(x => x.CoreVentilation?.ZoneIds ?? Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>()).Select(x => x.Value).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] { za, zb }.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal) == true, "ventilation preset ownership covers each mixed-use ZoneId exactly once", string.Join(" | ", model.Systems?.Ventilation.Select(x => $"{x.CoreVentilation?.Id}:{string.Join(',', x.CoreVentilation?.ZoneIds.Select(z => z.Value) ?? Array.Empty<string>())}") ?? Array.Empty<string>()));
    Check(!model.AuthoringDiagnostics.Any(IsError), "same-group model authoring ready", Diagnostics(model.AuthoringDiagnostics));

    var data = Calculate(model);
    Check(data.Status != "Failed", "same-group complete calculation executes", data.Status + " | " + Diagnostics(data.Diagnostics));
    Check(data.UseOwnershipByZoneId.Count == 2 && data.UseOwnershipByZoneId[za].UsageProfileId == "OFFICE" && data.UseOwnershipByZoneId[zb].UsageProfileId == "EDUCATION", "result preserves stable use ownership", ResultOwnershipSummary(data));
    Check(data.PhysicalAnalysis?.Zones.Count == 2, "same-group physical result has two zones", $"zones={data.PhysicalAnalysis?.Zones.Count}");
    Check(data.PhysicalAnalysis?.Zones.Single(x => x.ZoneId == za).UsageProfileId == "OFFICE" && data.PhysicalAnalysis?.Zones.Single(x => x.ZoneId == zb).UsageProfileId == "EDUCATION", "physical rows carry correct use profile", PhysicalSummary(data));
    var expectedOrder = new[] { za, zb }.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    Check(data.ThermalBalance?.Zones.Select(x => x.ZoneId).SequenceEqual(expectedOrder, StringComparer.Ordinal) == true, "thermal rows stable deterministic ZoneId order", ThermalSummary(data));
    if (data.ThermalBalance is { } thermal)
    {
        thermal.Validate();
        Check(Close(thermal.AnnualHeatingNeedKilowattHours, thermal.Zones.Sum(x => x.AnnualHeatingNeedKilowattHours)), "building heating aggregate equals exact zone sum", ThermalSummary(data));
        Check(Close(thermal.AnnualCoolingNeedKilowattHours, thermal.Zones.Sum(x => x.AnnualCoolingNeedKilowattHours)), "building cooling aggregate equals exact zone sum", ThermalSummary(data));
    }
}

void RunThreeUseCrossRegulatoryMixed()
{
    var model = BuildModel(new[]
    {
        ("Z_RES", "WG_1_2", false, 100.0, 300.0),
        ("Z_OFF", "OFFICE", true, 140.0, 420.0),
        ("Z_EDU", "EDUCATION", true, 160.0, 480.0),
    });
    var zRes = ZoneId(model, "Z_RES");
    var zOff = ZoneId(model, "Z_OFF");
    var zEdu = ZoneId(model, "Z_EDU");
    var expected = new[] { zRes, zOff, zEdu }.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    Check(model.IsMixedUse, "three-use model is physical mixed-use", model.Summary);
    Check(model.IsMixedRegulatoryUse, "three-use model is regulatory mixed-use", model.Summary);
    Check(model.RegulatoryPartitions.Count == 2, "three-use two regulatory partitions", PartitionSummary(model));
    Check(model.UseOwnershipByZoneId.Count == 3, "three-use all ZoneIds owned exactly once", OwnershipSummary(model));
    Check(model.UseOwnershipByZoneId[zRes].RegulatoryPartitionId == "AT2025-RES" && model.UseOwnershipByZoneId[zOff].RegulatoryPartitionId == "AT2025-NWG" && model.UseOwnershipByZoneId[zEdu].RegulatoryPartitionId == "AT2025-NWG", "three-use profile-to-partition mapping correct", OwnershipSummary(model));
    Check(model.RegulatoryPartitions.Single(x => x.PartitionId == "AT2025-NWG").UsageProfileIdByZoneId.Count == 2, "NWG partition retains two distinct uses", PartitionSummary(model));
    Check(!model.AuthoringDiagnostics.Any(IsError), "three-use model authoring ready", Diagnostics(model.AuthoringDiagnostics));

    var data = Calculate(model);
    Check(data.Status != "Failed", "three-use complete calculation executes", data.Status + " | " + Diagnostics(data.Diagnostics));
    Check(!data.Diagnostics.Any(x => x.Code is "EAW-GH-MIXED-205" or "EAW-GH-MIXED-206"), "three-use aggregate exact coverage diagnostics clean", Diagnostics(data.Diagnostics));
    Check(data.PhysicalAnalysis?.Zones.Select(x => x.ZoneId).SequenceEqual(expected, StringComparer.Ordinal) == true, "three-use physical aggregation deterministic", PhysicalSummary(data));
    Check(data.PhysicalAnalysis?.Zones.All(x => !string.IsNullOrWhiteSpace(x.UsageProfileId) && !string.IsNullOrWhiteSpace(x.RegulatoryPartitionId)) == true, "three-use physical rows keep use and partition provenance", PhysicalSummary(data));
    Check(data.ThermalBalance?.Zones.Select(x => x.ZoneId).SequenceEqual(expected, StringComparer.Ordinal) == true, "three-use thermal aggregation deterministic", ThermalSummary(data));
    Check(data.Scenarios.Count == 6 && data.Scenarios.All(x => x.RegulatoryPartitions.Count == 2), "three-use scenario evidence remains partition-specific", string.Join(" | ", data.Scenarios.Select(x => $"{x.ScenarioId}:{x.RegulatoryPartitions.Count}")));
    Check(data.Scenarios.All(sc => sc.RegulatoryPartitions.SelectMany(p => p.ZoneIds).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(expected, StringComparer.Ordinal)), "scenario partition evidence covers all stable ZoneIds", string.Join(" | ", data.Scenarios.SelectMany(sc => sc.RegulatoryPartitions).Select(p => $"{p.PartitionId}:{string.Join(',', p.ZoneIds)}")));
    data.ThermalBalance?.Validate();
}

void RunPermutationInvariant()
{
    var modelA = BuildModel(new[]
    {
        ("ZA", "OFFICE", true, 120.0, 360.0),
        ("ZB", "EDUCATION", true, 180.0, 540.0),
    });
    var modelB = BuildModel(new[]
    {
        ("ZB", "EDUCATION", true, 180.0, 540.0),
        ("ZA", "OFFICE", true, 120.0, 360.0),
    });
    var idsA = new[] { ZoneId(modelA, "ZA"), ZoneId(modelA, "ZB") };
    var idsB = new[] { ZoneId(modelB, "ZA"), ZoneId(modelB, "ZB") };
    Check(idsA.SequenceEqual(idsB, StringComparer.Ordinal), "zone ids independent of input list order", $"A={string.Join(',', idsA)} B={string.Join(',', idsB)}");
    var a = Calculate(modelA);
    var b = Calculate(modelB);
    Check(a.ThermalBalance is not null && b.ThermalBalance is not null, "permutation thermal results available", $"A={a.Status};B={b.Status}");
    if (a.ThermalBalance is { } ta && b.ThermalBalance is { } tb)
    {
        foreach (var zoneId in idsA)
        {
            var za = ta.Zones.Single(x => x.ZoneId == zoneId);
            var zb = tb.Zones.Single(x => x.ZoneId == zoneId);
            Check(Close(za.AnnualHeatingNeedKilowattHours, zb.AnnualHeatingNeedKilowattHours), $"permutation heating invariant {zoneId}", $"{za.AnnualHeatingNeedKilowattHours:R} vs {zb.AnnualHeatingNeedKilowattHours:R}");
            Check(Close(za.AnnualCoolingNeedKilowattHours, zb.AnnualCoolingNeedKilowattHours), $"permutation cooling invariant {zoneId}", $"{za.AnnualCoolingNeedKilowattHours:R} vs {zb.AnnualCoolingNeedKilowattHours:R}");
        }
        Check(Close(ta.AnnualHeatingNeedKilowattHours, tb.AnnualHeatingNeedKilowattHours) && Close(ta.AnnualCoolingNeedKilowattHours, tb.AnnualCoolingNeedKilowattHours), "permutation building totals invariant", $"H {ta.AnnualHeatingNeedKilowattHours:R}/{tb.AnnualHeatingNeedKilowattHours:R}; C {ta.AnnualCoolingNeedKilowattHours:R}/{tb.AnnualCoolingNeedKilowattHours:R}");
    }
}

void RunUseChangeIsolation()
{
    var baselineModel = BuildModel(new[]
    {
        ("ZA", "OFFICE", true, 120.0, 360.0),
        ("ZB", "EDUCATION", true, 180.0, 540.0),
    });
    var changedModel = BuildModel(new[]
    {
        ("ZA", "RESTAURANT", true, 120.0, 360.0),
        ("ZB", "EDUCATION", true, 180.0, 540.0),
    });
    var baselineZa = ZoneId(baselineModel, "ZA");
    var changedZa = ZoneId(changedModel, "ZA");
    var baselineZb = ZoneId(baselineModel, "ZB");
    var changedZb = ZoneId(changedModel, "ZB");
    Check(baselineZa == changedZa && baselineZb == changedZb, "ZoneId remains stable when Use changes", $"ZA {baselineZa}/{changedZa}; ZB {baselineZb}/{changedZb}");
    var baseline = Calculate(baselineModel);
    var changed = Calculate(changedModel);
    var bA = baseline.PhysicalAnalysis!.Zones.Single(x => x.ZoneId == baselineZa);
    var cA = changed.PhysicalAnalysis!.Zones.Single(x => x.ZoneId == changedZa);
    var bB = baseline.PhysicalAnalysis!.Zones.Single(x => x.ZoneId == baselineZb);
    var cB = changed.PhysicalAnalysis!.Zones.Single(x => x.ZoneId == changedZb);
    Check(bA.UsageProfileId == "OFFICE" && cA.UsageProfileId == "RESTAURANT", "use change attaches to intended ZoneId", $"{bA.UsageProfileId}->{cA.UsageProfileId}");
    Check(bB.UsageProfileId == "EDUCATION" && cB.UsageProfileId == "EDUCATION", "neighbor use ownership unchanged", $"{bB.UsageProfileId}/{cB.UsageProfileId}");
    Check(!SeriesClose(bA.HeatingDemand, cA.HeatingDemand) || !SeriesClose(bA.CoolingDemand, cA.CoolingDemand) || !SeriesClose(bA.InternalGainsHeating, cA.InternalGainsHeating), "changed use changes intended zone physics", $"H={bA.HeatingDemand.Sum():R}->{cA.HeatingDemand.Sum():R}; gains={bA.InternalGainsHeating.Sum():R}->{cA.InternalGainsHeating.Sum():R}");
    Check(SeriesClose(bB.HeatingDemand, cB.HeatingDemand) && SeriesClose(bB.CoolingDemand, cB.CoolingDemand) && SeriesClose(bB.InternalGainsHeating, cB.InternalGainsHeating), "unchanged zone physics is isolated from neighbor use reassignment", $"H={bB.HeatingDemand.Sum():R}/{cB.HeatingDemand.Sum():R}; gains={bB.InternalGainsHeating.Sum():R}/{cB.InternalGainsHeating.Sum():R}");
}

EawModel BuildModel((string Id, string Profile, bool Cooled, double Area, double Volume)[] specs)
{
    var zones = specs.Select(s => CreateZone(s.Profile, s.Id, s.Cooled, s.Area, s.Volume)).ToArray();
    var surfaces = specs.Zip(zones, (s, z) => CreateSurface(z, $"{s.Id}-WALL", 60.0 + s.Area * 0.2)).ToArray();
    var building = Solve<EawBuildingGoo>(new EawGeometryBuildingComponent(), new GH_TestDataAccess()
        .WithInput(0, zones.Cast<object>().ToArray()).WithInput(1, surfaces.Cast<object>().ToArray())
        .WithInput(2, Array.Empty<object>()).WithInput(3, Array.Empty<object>()));
    var systems = Solve<EawBuildingSystemsGoo>(new EawSystemPresetsComponent(), new GH_TestDataAccess()
        .WithInput(0, zones.Cast<object>().ToArray())
        .WithInput(1, "DISTRICT_HEATING")
        .WithInput(2, "AIR_COOLED_ROOM_COMPRESSION")
        .WithInput(3, "NATURAL")
        .WithInput(5, "Automatic"));
    return Solve<EawModelGoo>(new EawProjectModelComponent(), new GH_TestDataAccess()
        .WithInput(0, location).WithInput(1, building).WithInput(2, systems).WithInput(3, metadata)).Value;
}

EawCalculationResultData Calculate(EawModel model)
{
    EnergyAssessmentWorker.ClearCache();
    var result = Solve<EawResultGoo>(new EawCalculateCompleteComponent(), new GH_TestDataAccess().WithInput(0, model).WithInput(1, true));
    return result.Value.Data ?? throw new InvalidOperationException("Complete Calculation emitted no data.");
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
    var layer = EawMaterialLayerLibrary.CreateDeclared($"L-{id}", "Concrete", 0.20, 2.0, 2400, 1000, "M2Closure1");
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

void Check(bool condition, string name, string detail)
{
    checks++;
    if (!condition) failures.Add($"FAIL {name}: {detail}");
}

bool Close(double a, double b) => Math.Abs(a - b) <= 1e-7 * Math.Max(1.0, Math.Max(Math.Abs(a), Math.Abs(b)));
bool SeriesClose(IReadOnlyList<double> a, IReadOnlyList<double> b) => a.Count == b.Count && a.Zip(b, Close).All(x => x);
string ZoneId(EawModel model, string zoneName) => model.CoreProject?.UseZones.Single(x => x.Name == zoneName).Id.Value ?? throw new InvalidOperationException($"Zone {zoneName} not found.");
bool IsError(EawDiagnosticEntry d) => string.Equals(d.Severity, "Error", StringComparison.OrdinalIgnoreCase);
string Diagnostics(IEnumerable<EawDiagnosticEntry> entries) => string.Join(" | ", entries.Select(x => $"{x.Severity}:{x.Code}:{x.Message}"));
string OwnershipSummary(EawModel model) => string.Join(" | ", model.UseOwnershipByZoneId.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value.UsageProfileId}:{x.Value.RegulatoryPartitionId}"));
string ResultOwnershipSummary(EawCalculationResultData data) => string.Join(" | ", data.UseOwnershipByZoneId.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value.UsageProfileId}:{x.Value.RegulatoryPartitionId}"));
string PartitionSummary(EawModel model) => string.Join(" | ", model.RegulatoryPartitions.Select(x => $"{x.PartitionId}:{string.Join(',', x.ZoneIds)}:{string.Join(',', x.UsageProfileIdByZoneId.OrderBy(y => y.Key).Select(y => $"{y.Key}={y.Value}"))}"));
string PhysicalSummary(EawCalculationResultData data) => string.Join(" | ", data.PhysicalAnalysis?.Zones.Select(x => $"{x.ZoneId}:{x.UsageProfileId}:{x.RegulatoryPartitionId}:H={x.HeatingDemand.Sum():0.###}:C={x.CoolingDemand.Sum():0.###}") ?? Array.Empty<string>());
string ThermalSummary(EawCalculationResultData data) => data.ThermalBalance is null ? "null" : string.Join(" | ", data.ThermalBalance.Zones.Select(x => $"{x.ZoneId}:H={x.AnnualHeatingNeedKilowattHours:0.###}:C={x.AnnualCoolingNeedKilowattHours:0.###}"));

sealed record ZoneGeometryProxy(double GrossFloorAreaDocumentUnitsSquared, double VolumeDocumentUnitsCubed, double BoundaryAreaDocumentUnitsSquared, int ConditionedStoreys, string GeometrySignature) : IEawZoneGeometryProxy;
sealed record SurfaceGeometryProxy(double AreaDocumentUnitsSquared, double NormalX, double NormalY, double NormalZ, string GeometrySignature) : IEawSurfaceGeometryProxy;
