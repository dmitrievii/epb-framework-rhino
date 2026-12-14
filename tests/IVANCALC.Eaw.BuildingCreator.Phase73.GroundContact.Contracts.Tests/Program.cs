using IVANCALC.BuildingCreator.Core;

var checks = 0;
void Require(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL: " + name);
    checks++;
}
void Near(double actual, double expected, double tolerance, string name)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance)
        throw new Exception($"FAIL: {name}: actual={actual:R}, expected={expected:R}");
    checks++;
}

var region = new GroundContactRegionRecord
{
    GroundContactRegionId = "GROUND_TEST",
    BuildingId = "B1",
    FloorAreaM2 = 100.0,
    ExposedPerimeterM = 40.0,
    GroundElevationM = 0.0,
    FloorElevationM = -2.0,
    MeanBasementDepthM = 2.0,
    ZoneIds = new[] { "Z1", "Z2" },
    GroundBoundaryIds = new[] { "GB1", "GB2" }
};

var snapshot = new BuildingModelSnapshot
{
    ModelId = "MODEL_TEST",
    GroundElevationM = 0.0,
    GroundContactRegions = new[] { region },
    IsValid = true
};

Require(snapshot.SchemaVersion is "1.3.0-alpha.1" or "1.4.0-alpha.1", "Phase 7.3 ground contract retained in cumulative schema");
Require(snapshot.ComponentVersion.Contains("phase7.3-ground-contact-regions", StringComparison.Ordinal) || snapshot.ComponentVersion.Contains("phase7.4-analytical-junctions", StringComparison.Ordinal) || snapshot.ComponentVersion.Contains("phase7.22-m2-geometry-closure", StringComparison.Ordinal), "Phase 7.3 ground contract retained in cumulative component");
Require(snapshot.GroundContactRegions.Count == 1, "one ground contact region");
Require(snapshot.GroundContactRegions[0].ZoneIds.SequenceEqual(new[] { "Z1", "Z2" }), "zone ownership preserved");
Require(snapshot.GroundContactRegions[0].GroundBoundaryIds.SequenceEqual(new[] { "GB1", "GB2" }), "ground-boundary provenance preserved");
Near(snapshot.GroundContactRegions[0].FloorAreaM2, 100.0, 0, "analytical area field");
Near(snapshot.GroundContactRegions[0].ExposedPerimeterM, 40.0, 0, "analytical perimeter field");
Near(snapshot.GroundContactRegions[0].MeanBasementDepthM, 2.0, 0, "mean basement depth field");
Require(snapshot.GroundContactRegions[0].ExposedPerimeterM > 0.0, "contract exposes positive perimeter rather than inferred U-only ground data");

Console.WriteLine($"BUILDINGCREATOR PHASE 7.3 GROUND CONTACT CONTRACT TESTS PASS: {checks} checks");
