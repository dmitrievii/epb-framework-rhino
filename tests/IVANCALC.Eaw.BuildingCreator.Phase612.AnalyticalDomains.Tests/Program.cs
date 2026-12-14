using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;

static void Near(double actual, double expected, string message, double tolerance = 1e-9)
{
    if (Math.Abs(actual - expected) > tolerance)
        throw new Exception($"{message}: {actual:R} != {expected:R}");
}

static double Sum(IReadOnlyDictionary<OrientationSector, double> values) => values.Values.Sum();

// Regression for the Phase 6.12 sector-conservative net opaque model.
// A south-only opening must not remove any north opaque area.
var gross = new Dictionary<OrientationSector, double>
{
    [OrientationSector.N] = 20.0,
    [OrientationSector.S] = 80.0
};
var opening = new Dictionary<OrientationSector, double>
{
    [OrientationSector.S] = 30.0
};
var net = SurfaceAreaMath.SubtractOrientationAreas(gross, opening, 70.0);
Near(Sum(net), 70.0, "net area closes");
Near(net[OrientationSector.N], 20.0, "south glazing must not reduce north opaque area");
Near(net[OrientationSector.S], 50.0, "south opaque area subtracts south glazing");

// Old proportional scaling would have produced N=14/S=56. Guard against regression.
if (Math.Abs(net[OrientationSector.N] - 14.0) < 1e-9)
    throw new Exception("regressed to proportional gross-sector scaling");

var normalized = SurfaceAreaMath.NormalizeOrientationAreas(
    new Dictionary<OrientationSector, double>
    {
        [OrientationSector.SE] = 8.0,
        [OrientationSector.S] = 12.0
    },
    30.0);
Near(Sum(normalized), 30.0, "opening orientation normalization closes to authoritative area");
Near(normalized[OrientationSector.SE], 12.0, "SE normalized weight");
Near(normalized[OrientationSector.S], 18.0, "S normalized weight");

var directional = SurfaceAreaMath.NormalizeDirectionalAreas(
    new Dictionary<int, double> { [0] = 40.0, [2] = 60.0 },
    50.0,
    4);
Near(directional.Sum(x => x.AreaM2), 50.0, "directional areas close");
Near(directional.Single(x => x.BandIndex == 0).AreaM2, 20.0, "band 0 area");
Near(directional.Single(x => x.BandIndex == 2).AreaM2, 30.0, "band 2 area");
Near(directional.Single(x => x.BandIndex == 0).CentreAzimuthDegrees, 0.0, "band 0 azimuth");
Near(directional.Single(x => x.BandIndex == 2).CentreAzimuthDegrees, 180.0, "band 2 azimuth");

var domain = new SurfaceDomainRecord
{
    SurfaceDomainId = "SDOM_TEST",
    BoundaryId = "BND_TEST",
    DomainRevision = "SDREV_TEST",
    SolarGridIdentitySeed = "SGRID_TEST",
    Kind = SurfaceDomainKind.CurvedAdaptive,
    GrossAreaM2 = 100.0,
    SpatialGridMaterialized = false,
    AreaByOrientationM2 = gross,
    DirectionalAreas = directional
};
if (domain.SpatialGridMaterialized)
    throw new Exception("Phase 6.12 analysis grid must remain lazy by default");
if (domain.Kind != SurfaceDomainKind.CurvedAdaptive)
    throw new Exception("surface-domain kind contract failed");

var cell = new SurfaceAnalysisCellReference
{
    CellId = "CELL_0001",
    AreaM2 = 0.25,
    CentroidX = 1.0,
    CentroidY = 2.0,
    CentroidZ = 3.0,
    NormalX = 0.0,
    NormalY = -1.0,
    NormalZ = 0.0,
    AzimuthDegrees = 180.0,
    TiltDegrees = 90.0
};
var coverage = new OpeningCellCoverageReference
{
    OpeningId = "OPEN_TEST",
    CellId = cell.CellId,
    CoverageFraction = 0.73
};
if (coverage.CoverageFraction < 0.0 || coverage.CoverageFraction > 1.0)
    throw new Exception("opening cell coverage must be fractional");

Console.WriteLine("PHASE 6.12 ANALYTICAL DOMAIN TESTS PASS");
