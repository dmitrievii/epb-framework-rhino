using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

var failures = new List<string>();
var checks = 0;
EawRhinoUnitContext.SetTestOverride(0.001, "Millimeters");

var location = Solve<EawLocationGoo>(new EawProjectLocationComponent(), new GH_TestDataAccess()
    .WithInput(0, "Schladming").WithInput(1, 67612).WithInput(2, 750.0).WithInput(3, "Site"));
var metadata = Solve<EawProjectMetadataGoo>(new EawProjectMetadataComponent(), new GH_TestDataAccess().WithInput(0, "M2 Closure 3 Results"));

RunMonthlyMixedUseSummary();
RunCrossRegulatorySummary();
RunHourlySimultaneousPeak();
RunMetadataFailClosed();

EawRhinoUnitContext.SetTestOverride(null);
if (failures.Count > 0)
{
    Console.Error.WriteLine($"M2 CLOSURE 3 UNIFIED RESULTS FAILED: {failures.Count}/{checks}");
    foreach (var f in failures) Console.Error.WriteLine(f);
    return 1;
}
Console.WriteLine($"M2 CLOSURE 3 UNIFIED RESULTS PASS: {checks} checks");
return 0;

void RunMonthlyMixedUseSummary()
{
    var model = BuildModel(new[]
    {
        ("ZA", "OFFICE", true, 120.0, 360.0),
        ("ZB", "EDUCATION", true, 180.0, 540.0),
    });
    var data = Calculate(model);
    Check(data.ThermalBalance is not null, "monthly thermal balance available", data.Status);
    Check(data.ThermalSummary is not null, "monthly unified summary materialized", data.Status);
    var thermal = data.ThermalBalance!;
    var summary = data.ThermalSummary!;
    thermal.Validate(); summary.Validate();

    var expectedIds = model.UseOwnershipByZoneId.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    Check(thermal.ZoneMetadataByZoneId.Keys.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(expectedIds, StringComparer.Ordinal), "thermal metadata exact ZoneId coverage", Metadata(thermal));
    Check(summary.Zones.Select(x => x.ScopeId).SequenceEqual(expectedIds, StringComparer.Ordinal), "summary deterministic ZoneId order", Summary(summary));
    Check(summary.Zones.All(x => !string.IsNullOrWhiteSpace(x.UsageProfileId)), "summary carries UsageProfileId for every zone", Summary(summary));
    Check(summary.Zones.Single(x => x.UsageProfileId == "OFFICE").FloorAreaSquareMetres == 120.0, "office summary carries exact floor area", Summary(summary));
    Check(summary.Zones.Single(x => x.UsageProfileId == "EDUCATION").FloorAreaSquareMetres == 180.0, "education summary carries exact floor area", Summary(summary));
    Check(Close(summary.Building.FloorAreaSquareMetres ?? -1, 300.0), "building floor area exact zone sum", Summary(summary));
    Check(Close(summary.Building.AnnualHeatingNeedKilowattHours, summary.Zones.Sum(x => x.AnnualHeatingNeedKilowattHours)), "building annual heating exact zone sum", Summary(summary));
    Check(Close(summary.Building.AnnualCoolingNeedKilowattHours, summary.Zones.Sum(x => x.AnnualCoolingNeedKilowattHours)), "building annual cooling exact zone sum", Summary(summary));
    for (var m = 0; m < 12; m++)
    {
        Check(Close(summary.Building.MonthlyHeatingNeedKilowattHours[m], summary.Zones.Sum(x => x.MonthlyHeatingNeedKilowattHours[m])), $"building heating month {m+1} exact zone sum", Summary(summary));
        Check(Close(summary.Building.MonthlyCoolingNeedKilowattHours[m], summary.Zones.Sum(x => x.MonthlyCoolingNeedKilowattHours[m])), $"building cooling month {m+1} exact zone sum", Summary(summary));
    }
    Check(summary.Building.PeakHeatingLoadWatts is null && summary.Building.PeakCoolingLoadWatts is null, "monthly route does not invent hourly peaks", Summary(summary));

    // Existing reader remains one public scope-safe path and must agree with summary annual values.
    var buildingH = EpbThermalBalanceSeriesReader.ReadMonthlyNeed(thermal, null, EpbResultQuantity.HeatingNeed);
    var officeId = thermal.ZoneMetadataByZoneId.Single(x => x.Value.UsageProfileId == "OFFICE").Key;
    var officeH = EpbThermalBalanceSeriesReader.ReadMonthlyNeed(thermal, officeId, EpbResultQuantity.HeatingNeed);
    Check(Close(buildingH.ReportingValues().Sum(), summary.Building.AnnualHeatingNeedKilowattHours), "reader building annual agrees with summary", $"{buildingH.ReportingValues().Sum():R}/{summary.Building.AnnualHeatingNeedKilowattHours:R}");
    Check(Close(officeH.ReportingValues().Sum(), summary.Zones.Single(x => x.ScopeId == officeId).AnnualHeatingNeedKilowattHours), "reader zone annual agrees with summary", $"{officeH.ReportingValues().Sum():R}");
}

void RunCrossRegulatorySummary()
{
    var model = BuildModel(new[]
    {
        ("Z_RES", "WG_1_2", false, 100.0, 300.0),
        ("Z_OFF", "OFFICE", true, 140.0, 420.0),
        ("Z_EDU", "EDUCATION", true, 160.0, 480.0),
    });
    var data = Calculate(model);
    var thermal = data.ThermalBalance ?? throw new InvalidOperationException("Cross-regulatory thermal result missing.");
    var summary = data.ThermalSummary ?? throw new InvalidOperationException("Cross-regulatory summary missing.");
    thermal.Validate(); summary.Validate();
    Check(thermal.ZoneMetadataByZoneId.Count == 3, "cross-regulatory metadata has three zones", Metadata(thermal));
    Check(summary.Zones.Select(x => x.UsageProfileId).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] { "EDUCATION", "OFFICE", "WG_1_2" }, StringComparer.Ordinal), "cross-regulatory exact uses preserved", Summary(summary));
    Check(summary.Zones.Count(x => x.RegulatoryPartitionId == "AT2025-NWG") == 2 && summary.Zones.Count(x => x.RegulatoryPartitionId == "AT2025-RES") == 1, "summary preserves regulatory partition provenance without conflating Use", Summary(summary));
    Check(Close(summary.Building.FloorAreaSquareMetres ?? -1, 400.0), "cross-regulatory building area exact", Summary(summary));
    Check(data.UseOwnershipByZoneId.All(x => thermal.ZoneMetadataByZoneId[x.Key].UsageProfileId == x.Value.UsageProfileId), "result ownership and thermal metadata agree", Metadata(thermal));
}

void RunHourlySimultaneousPeak()
{
    var source = new EpbSourceReference("TEST", "1", "M2 closure 3");
    var months1 = Enumerable.Range(1,12).Select(m => new EpbThermalBalanceMonthResult(m, m == 1 ? 1.0 : 0.0, 0, null,null,null,null,null,null,null,null,null,null)).ToArray();
    var months2 = Enumerable.Range(1,12).Select(m => new EpbThermalBalanceMonthResult(m, m == 1 ? 1.0 : 0.0, 0, null,null,null,null,null,null,null,null,null,null)).ToArray();
    var h1 = new EpbThermalBalanceHourlyResult(new[] {1000d,0d}, new[] {20d,20d}, new[] {20d,20d}, new[] {20d,20d}, new[] {0d,0d}, 0, 2) { MonthIndexOneBased = new[] {1,1} };
    var h2 = new EpbThermalBalanceHourlyResult(new[] {0d,1000d}, new[] {21d,21d}, new[] {21d,21d}, new[] {21d,21d}, new[] {0d,0d}, 0, 2) { MonthIndexOneBased = new[] {1,1} };
    var z1 = new EpbThermalBalanceZoneResult("Z1", months1, 1, 0, 1000, 0, h1);
    var z2 = new EpbThermalBalanceZoneResult("Z2", months2, 1, 0, 1000, 0, h2);
    var result = new EpbThermalBalanceResult("TEST", EpbThermalBalanceMethod.Hourly, "Hourly", "TEST", new[] {z1,z2}, 2, 0, Array.Empty<string>(), new[] {source})
    {
        ZoneMetadataByZoneId = new Dictionary<string,EpbThermalBalanceZoneMetadata>(StringComparer.Ordinal)
        {
            ["Z1"] = new("Z1","Zone 1","OFFICE","NonResidential","P",40),
            ["Z2"] = new("Z2","Zone 2","EDUCATION","NonResidential","P",60),
        }
    };
    var summary = EpbThermalBalanceSummaryReader.Read(result);
    Check(Close(summary.Zones.Sum(x => x.PeakHeatingLoadWatts ?? 0), 2000), "synthetic sum of independent zone peaks is 2000 W", Summary(summary));
    Check(Close(summary.Building.PeakHeatingLoadWatts ?? -1, 1000), "building hourly peak uses simultaneous summed load, not sum of zone peaks", Summary(summary));
    Check(Close(summary.Building.FloorAreaSquareMetres ?? -1, 100), "hourly summary building area exact", Summary(summary));
    var buildingLoad = EpbThermalBalanceSeriesReader.ReadBuilding(result, EpbResultQuantity.HeatingLoad);
    Check(buildingLoad.Values.SequenceEqual(new[] {1000d,1000d}), "building hourly additive series exact", string.Join(',', buildingLoad.Values));
    var rejected = false;
    try { _ = EpbThermalBalanceSeriesReader.ReadBuilding(result, EpbResultQuantity.AirTemperature); }
    catch (InvalidOperationException) { rejected = true; }
    Check(rejected, "multi-zone temperature is not silently averaged", "ReadBuilding(AirTemperature)");
}

void RunMetadataFailClosed()
{
    var rows = Enumerable.Range(1,12).Select(m => new EpbThermalBalanceMonthResult(m,0,0,null,null,null,null,null,null,null,null,null,null)).ToArray();
    var result = new EpbThermalBalanceResult("TEST", EpbThermalBalanceMethod.Monthly, "Monthly", "TEST", new[] { new EpbThermalBalanceZoneResult("Z",rows,0,0) }, 0, 0, Array.Empty<string>(), Array.Empty<EpbSourceReference>())
    {
        ZoneMetadataByZoneId = new Dictionary<string,EpbThermalBalanceZoneMetadata>(StringComparer.Ordinal)
        {
            ["WRONG"] = new("WRONG","Wrong","OFFICE","NWG","P",10),
        }
    };
    var rejected = false;
    try { result.Validate(); } catch (InvalidOperationException) { rejected = true; }
    Check(rejected, "metadata coverage mismatch fails closed", "wrong metadata key");
}

EawModel BuildModel((string Id, string Profile, bool Cooled, double Area, double Volume)[] specs)
{
    var zones = specs.Select(s => CreateZone(s.Profile, s.Id, s.Cooled, s.Area, s.Volume)).ToArray();
    var surfaces = specs.Zip(zones, (s, z) => CreateSurface(z, $"{s.Id}-WALL", 60.0 + s.Area * 0.2)).ToArray();
    var building = Solve<EawBuildingGoo>(new EawGeometryBuildingComponent(), new GH_TestDataAccess()
        .WithInput(0, zones.Cast<object>().ToArray()).WithInput(1, surfaces.Cast<object>().ToArray())
        .WithInput(2, Array.Empty<object>()).WithInput(3, Array.Empty<object>()));
    var systems = Solve<EawBuildingSystemsGoo>(new EawSystemPresetsComponent(), new GH_TestDataAccess()
        .WithInput(0, zones.Cast<object>().ToArray()).WithInput(1, "DISTRICT_HEATING")
        .WithInput(2, "AIR_COOLED_ROOM_COMPRESSION").WithInput(3, "NATURAL").WithInput(5, "Automatic"));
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
    var layer = EawMaterialLayerLibrary.CreateDeclared($"L-{id}", "Concrete", 0.20, 2.0, 2400, 1000, "M2Closure3");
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
        throw new InvalidOperationException($"{component.Name} did not emit {typeof(T).Name}.");
    return typed;
}

void Check(bool condition, string name, string detail)
{
    checks++;
    if (!condition) failures.Add($"FAIL {name}: {detail}");
}

bool Close(double a, double b) => Math.Abs(a-b) <= 1e-7 * Math.Max(1d, Math.Max(Math.Abs(a), Math.Abs(b)));
string Metadata(EpbThermalBalanceResult r) => string.Join(" | ", r.ZoneMetadataByZoneId.OrderBy(x=>x.Key).Select(x=>$"{x.Key}:{x.Value.UsageProfileId}:{x.Value.RegulatoryPartitionId}:A={x.Value.FloorAreaSquareMetres:0.###}"));
string Summary(EpbThermalBalanceSummarySet s) => $"B:A={s.Building.FloorAreaSquareMetres:0.###}:H={s.Building.AnnualHeatingNeedKilowattHours:0.###}:C={s.Building.AnnualCoolingNeedKilowattHours:0.###}:PeakH={s.Building.PeakHeatingLoadWatts:0.###} | " + string.Join(" | ", s.Zones.Select(x=>$"{x.ScopeId}:{x.UsageProfileId}:{x.RegulatoryPartitionId}:A={x.FloorAreaSquareMetres:0.###}:H={x.AnnualHeatingNeedKilowattHours:0.###}"));

sealed record ZoneGeometryProxy(double GrossFloorAreaDocumentUnitsSquared, double VolumeDocumentUnitsCubed, double BoundaryAreaDocumentUnitsSquared, int ConditionedStoreys, string GeometrySignature) : IEawZoneGeometryProxy;
sealed record SurfaceGeometryProxy(double AreaDocumentUnitsSquared, double NormalX, double NormalY, double NormalZ, string GeometrySignature) : IEawSurfaceGeometryProxy;
