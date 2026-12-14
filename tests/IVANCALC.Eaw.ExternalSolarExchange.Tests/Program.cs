using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;

var tests = new List<(string Name, Action Run)>
{
    ("manifest gross/net mapping", TestManifest),
    ("physical net opaque target bypasses algebraic reconstruction", TestPhysicalNetOpaque),
    ("import gross host minus opening", TestImport),
    ("import rejects stale result area", TestAreaFailClosed),
    ("import rejects incomplete hourly axis", TestTimeFailClosed),
    ("manifest rejects missing target geometry", TestMissingGeometry),
};
var passed = 0;
foreach (var test in tests)
{
    try { test.Run(); Console.WriteLine($"PASS {test.Name}"); passed++; }
    catch (Exception ex) { Console.WriteLine($"FAIL {test.Name}: {ex.Message}"); }
}
Console.WriteLine($"{passed}/{tests.Count} PASS");
return passed == tests.Count ? 0 : 1;

static void TestManifest()
{
    var model = Model();
    var built = EawSolarExchangeManifestFactory.Create(model, Bindings());
    Require(built.Manifest.IsReady, string.Join("; ", built.Manifest.Diagnostics));
    Require(built.Manifest.Targets.Count == 2, "target count");
    var opaque = built.Manifest.Targets.Single(x => x.SurfaceElementId == "SURF_OP");
    RequireClose(opaque.AreaM2, 8, "opaque net area");
    RequireClose(opaque.ExportedAreaM2, 10, "opaque gross exported area");
    Require(opaque.SubtractedSurfaceElementIds.SequenceEqual(new[] { "SURF_WIN" }), "opening subtraction identity");
    var win = built.Manifest.Targets.Single(x => x.SurfaceElementId == "SURF_WIN");
    Require(win.IsTransparent && win.SubtractedSurfaceElementIds.Count == 0, "window mapping");
    Require(built.OrderedTargetGeometry.Count == 2, "geometry order count");
}

static void TestPhysicalNetOpaque()
{
    var bindings = new[]
    {
        new EawSolarGeometryBinding("SURF_WIN", "WIN-REV", new object()),
        new EawSolarGeometryBinding("SURF_OP", "OP-REV", new object(), 8.0, true),
    };
    var built = EawSolarExchangeManifestFactory.Create(Model(), bindings);
    Require(built.Manifest.IsReady, string.Join("; ",built.Manifest.Diagnostics));
    var opaque=built.Manifest.Targets.Single(x=>x.SurfaceElementId=="SURF_OP");
    RequireClose(opaque.AreaM2,8,"physical net opaque analytical area");
    RequireClose(opaque.ExportedAreaM2,8,"physical net opaque exported area");
    Require(!opaque.RequiresNetOpaqueReconstruction && opaque.SubtractedSurfaceElementIds.Count==0,"physical net target must not subtract window after raytracing");
    var field=EawExternalSolarIrradianceImporter.Import(Package(built.Manifest,100,200,24),built.Manifest,Climate(24));
    RequireClose(field.Require("SURF_OP").TotalIncidentWattsPerSquareMetre[0],100,"physical net opaque irradiance remains direct raytraced value");
    Require(!field.Diagnostics.Any(x=>x.StartsWith("EXTERNAL_SOLAR_NET_OPAQUE_RECONSTRUCTED:SURF_OP",StringComparison.Ordinal)),"physical net target must not use legacy gross-minus-opening reconstruction");
}

static void TestImport()
{
    var built = EawSolarExchangeManifestFactory.Create(Model(), Bindings());
    var field = EawExternalSolarIrradianceImporter.Import(Package(built.Manifest, 100, 200, 24), built.Manifest, Climate(24));
    Require(field.IsReady, "field ready");
    var op = field.Require("SURF_OP");
    var win = field.Require("SURF_WIN");
    RequireClose(op.TotalIncidentWattsPerSquareMetre[0], 75, "net opaque total");
    RequireClose(win.TotalIncidentWattsPerSquareMetre[0], 200, "window total");
    RequireClose(op.DirectIncidentWattsPerSquareMetre![0], 55, "net opaque direct");
    RequireClose(op.DiffuseIncidentWattsPerSquareMetre![0], 20, "net opaque diffuse");
    Require(field.Diagnostics.Any(x => x.StartsWith("EXTERNAL_SOLAR_NET_OPAQUE_RECONSTRUCTED:SURF_OP", StringComparison.Ordinal)), "reconstruction diagnostic");
}

static void TestAreaFailClosed()
{
    var built = EawSolarExchangeManifestFactory.Create(Model(), Bindings());
    var p = Package(built.Manifest, 100, 200, 24);
    var list = (List<Dictionary<string, object>>)p["targetSummaries"];
    var opIndex = built.Manifest.Targets.Single(x => x.SurfaceElementId == "SURF_OP").TargetIndex;
    ((Dictionary<string, object>)list.Single(x => (int)x["sourceIndex"] == opIndex))["areaM2"] = 8.0;
    RequireThrows(() => EawExternalSolarIrradianceImporter.Import(p, built.Manifest, Climate(24)), "exported-area closure");
}

static void TestTimeFailClosed()
{
    var built = EawSolarExchangeManifestFactory.Create(Model(), Bindings());
    RequireThrows(() => EawExternalSolarIrradianceImporter.Import(Package(built.Manifest, 100, 200, 23), built.Manifest, Climate(24)), "hourlyTotalWhM2");
}

static void TestMissingGeometry()
{
    var model = Model();
    var built = EawSolarExchangeManifestFactory.Create(model, Bindings().Where(x => x.SurfaceElementId != "SURF_WIN").ToArray());
    Require(!built.Manifest.IsReady, "manifest must fail closed");
    Require(built.Manifest.Diagnostics.Any(x => x == "ERROR:EXTERNAL_SOLAR_GEOMETRY_MISSING:SURF_WIN"), "missing target diagnostic");
}

static BuildingModelSnapshot Model()
{
    var boundary = new BoundaryRecord
    {
        BoundaryId = "B1", BuildingId = "BLD", StoreyId = "S1", ZoneId = "Z1",
        GeometryRevision = "B-REV", SurfaceDomainId = "SD1", SurfaceDomainRevision = "SD-REV",
        Condition = BoundaryConditionKind.Outdoors, ThermalTreatment = ThermalBoundaryTreatment.External,
        WallLikeAreaM2 = 10, RoofLikeAreaM2 = 0, FloorLikeAreaM2 = 0,
        GrossAreaM2 = 10, OpeningAreaM2 = 2, NetOpaqueAreaM2 = 8,
        OpeningIds = new[] { "W1" }, SurfaceElementIds = new[] { "SURF_OP", "SURF_WIN" },
    };
    var opening = new OpeningRecord
    {
        OpeningId = "W1", BuildingId = "BLD", StoreyId = "S1", ZoneId = "Z1", HostBoundaryId = "B1",
        SurfaceElementId = "SURF_WIN", GeometryRevision = "WIN-REV", SurfaceDomainId = "SD1",
        Kind = SurfaceElementKind.Window, AreaM2 = 2, TiltDegrees = 90, AzimuthDegrees = 180,
    };
    return new BuildingModelSnapshot
    {
        ModelId = "MODEL_SOLAR_TEST", IsValid = true,
        Boundaries = new[] { boundary }, Openings = new[] { opening },
        SurfaceElements = new[]
        {
            new SurfaceElementRecord { SurfaceElementId="SURF_OP", ParentBoundaryId="B1", BuildingId="BLD", StoreyId="S1", ZoneId="Z1", GeometryRevision="OP-REV", SurfaceDomainId="SD1", Kind=SurfaceElementKind.OpaqueWall, Condition=BoundaryConditionKind.Outdoors, AreaM2=8, TiltDegrees=90, AzimuthDegrees=180 },
            new SurfaceElementRecord { SurfaceElementId="SURF_WIN", ParentBoundaryId="B1", BuildingId="BLD", StoreyId="S1", ZoneId="Z1", GeometryRevision="WIN-REV", SurfaceDomainId="SD1", Kind=SurfaceElementKind.Window, Condition=BoundaryConditionKind.Outdoors, AreaM2=2, TiltDegrees=90, AzimuthDegrees=180 },
        },
    };
}

static IReadOnlyList<EawSolarGeometryBinding> Bindings() => new[]
{
    new EawSolarGeometryBinding("SURF_WIN", "WIN-REV", new object()),
    new EawSolarGeometryBinding("SURF_OP", "OP-REV", new object()),
};

static EpbClimateDataset Climate(int count)
{
    var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
    var samples = Enumerable.Range(0, count).Select(i => new EpbWeatherSample(start.AddHours(i), 10, .5, 0, 0, 0, 2)).ToArray();
    return new EpbClimateDataset("CLIM", "TEST", 47, 15, 350, samples,
        new EpbSourceReference("TEST", "1", EvidenceStatus: EpbSourceEvidenceStatus.ValidationFixture),
        new EpbWeatherDatasetMetadata("TEST", null, EpbWeatherSourceKind.CustomHourly, EpbClimateDataConstructionKind.Synthetic, 0, 1, 365, DayOfWeek.Wednesday, EpbDaylightSavingTreatment.NotApplicable, false, EpbWeatherTimestampMeaning.IntervalEnd, null, "fixture"));
}

static Dictionary<string, object> Package(EawSolarExchangeManifest manifest, double grossTotal, double windowTotal, int count)
{
    var rows = new List<Dictionary<string, object>>();
    foreach (var t in manifest.Targets)
    {
        var isWindow = t.SurfaceElementId == "SURF_WIN";
        var total = isWindow ? windowTotal : grossTotal;
        var direct = isWindow ? 80d : 60d;
        var diffuse = isWindow ? 120d : 40d;
        rows.Add(new Dictionary<string, object>
        {
            ["sourceIndex"] = t.TargetIndex,
            ["areaM2"] = t.ExportedAreaM2,
            ["hourlyTotalWhM2"] = Enumerable.Repeat(total, count).ToArray(),
            ["hourlyDirectWhM2"] = Enumerable.Repeat(direct, count).ToArray(),
            ["hourlyDiffuseWhM2"] = Enumerable.Repeat(diffuse, count).ToArray(),
            ["hourlyReflectedWhM2"] = Enumerable.Repeat(0d, count).ToArray(),
        });
    }
    return new Dictionary<string, object>
    {
        ["packageType"] = "ivancalc_solar_radiation_results",
        ["schemaVersion"] = "1.6.0-alpha.7.0",
        ["targetCount"] = rows.Count,
        ["targetSummaries"] = rows,
    };
}

static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
static void RequireClose(double actual, double expected, string message) { if (Math.Abs(actual - expected) > 1e-9) throw new Exception($"{message}: {actual} != {expected}"); }
static void RequireThrows(Action action, string contains)
{
    try { action(); }
    catch (Exception ex) when (ex.Message.Contains(contains, StringComparison.OrdinalIgnoreCase)) { return; }
    throw new Exception($"expected exception containing '{contains}'");
}
