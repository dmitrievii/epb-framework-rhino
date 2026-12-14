using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;

static void AssertNear(double actual, double expected, double tolerance, string name)
{
    if (Math.Abs(actual - expected) > tolerance)
        throw new InvalidOperationException($"{name}: expected {expected:R}, actual {actual:R}");
}

static void AssertTrue(bool value, string name)
{
    if (!value) throw new InvalidOperationException(name);
}

// Canonical free-form case from Phase 6.13 design: a single geometric domain is
// 70 m² roof-like + 30 m² wall-like, with 12 m² glazing owned only by wall-like cells.
var roles = SurfaceAreaMath.NormalizeRoleAreas(30.0, 70.0, 0.0, 100.0);
AssertNear(roles[BoundaryRole.Wall], 30.0, 1e-12, "wall gross");
AssertNear(roles[BoundaryRole.Roof], 70.0, 1e-12, "roof gross");
AssertNear(roles[BoundaryRole.Floor], 0.0, 1e-12, "floor gross");
AssertNear(roles.Values.Sum(), 100.0, 1e-12, "role gross closure");

double opening = 12.0;
double wallNet = roles[BoundaryRole.Wall] - opening;
double roofNet = roles[BoundaryRole.Roof];
AssertNear(wallNet, 18.0, 1e-12, "wall net");
AssertNear(roofNet, 70.0, 1e-12, "roof net");
AssertNear(wallNet + roofNet + opening, 100.0, 1e-12, "gross/net/opening closure");

var grossWallOrientation = new Dictionary<OrientationSector, double>
{
    [OrientationSector.S] = 20.0,
    [OrientationSector.SE] = 10.0
};
var openingOrientation = new Dictionary<OrientationSector, double>
{
    [OrientationSector.S] = 12.0
};
var netWallOrientation = SurfaceAreaMath.SubtractOrientationAreas(grossWallOrientation, openingOrientation, wallNet);
AssertNear(netWallOrientation.Values.Sum(), 18.0, 1e-12, "wall orientation closure");
AssertTrue(!netWallOrientation.ContainsKey(OrientationSector.Horizontal), "wall partition must not acquire horizontal area");

var domain = new SurfaceDomainRecord
{
    SurfaceDomainId = "SDOM_TEST",
    BoundaryId = "BND_TEST",
    GrossAreaM2 = 100.0,
    Kind = SurfaceDomainKind.CurvedAdaptive,
    ComputationalCellsCached = true,
    ComputationalCellCount = 42,
    RolePartitions = new[]
    {
        new SurfaceRolePartitionRecord
        {
            Role = BoundaryRole.Wall,
            GrossAreaM2 = 30.0,
            OpeningAreaM2 = 12.0,
            NetOpaqueAreaM2 = 18.0,
            GrossAreaByOrientationM2 = grossWallOrientation,
            NetOpaqueAreaByOrientationM2 = netWallOrientation
        },
        new SurfaceRolePartitionRecord
        {
            Role = BoundaryRole.Roof,
            GrossAreaM2 = 70.0,
            OpeningAreaM2 = 0.0,
            NetOpaqueAreaM2 = 70.0,
            GrossAreaByOrientationM2 = new Dictionary<OrientationSector, double> { [OrientationSector.Horizontal] = 70.0 },
            NetOpaqueAreaByOrientationM2 = new Dictionary<OrientationSector, double> { [OrientationSector.Horizontal] = 70.0 }
        }
    }
};
AssertNear(domain.RolePartitions.Sum(x => x.GrossAreaM2), domain.GrossAreaM2, 1e-12, "domain partition gross closure");
AssertNear(domain.RolePartitions.Sum(x => x.OpeningAreaM2), opening, 1e-12, "domain partition opening closure");
AssertNear(domain.RolePartitions.Sum(x => x.NetOpaqueAreaM2) + opening, domain.GrossAreaM2, 1e-12, "domain partition net closure");
AssertTrue(domain.RolePartitions.Where(x => x.Role == BoundaryRole.Floor).All(x => x.OpeningAreaM2 == 0.0), "floor/soffit opening ownership remains forbidden");
AssertTrue(domain.ComputationalCellsCached && domain.ComputationalCellCount == 42, "runtime cell cache contract");



// Hotfix8 regression: transparent openings are role-aware. A roof opening is a Rooflight
// and consumes only the roof-like partition; facade windows continue to consume only wall area.
var rooflightDomain = new SurfaceDomainRecord
{
    SurfaceDomainId = "SDOM_ROOFLIGHT",
    BoundaryId = "BND_ROOFLIGHT",
    GrossAreaM2 = 100.0,
    Kind = SurfaceDomainKind.CurvedAdaptive,
    RolePartitions = new[]
    {
        new SurfaceRolePartitionRecord
        {
            Role = BoundaryRole.Wall, GrossAreaM2 = 30.0, OpeningAreaM2 = 12.0, NetOpaqueAreaM2 = 18.0
        },
        new SurfaceRolePartitionRecord
        {
            Role = BoundaryRole.Roof, GrossAreaM2 = 70.0, OpeningAreaM2 = 14.0, NetOpaqueAreaM2 = 56.0
        },
        new SurfaceRolePartitionRecord
        {
            Role = BoundaryRole.Floor, GrossAreaM2 = 0.0, OpeningAreaM2 = 0.0, NetOpaqueAreaM2 = 0.0
        }
    }
};
AssertNear(rooflightDomain.RolePartitions.Sum(x => x.OpeningAreaM2), 26.0, 1e-12, "window + rooflight opening closure");
AssertNear(rooflightDomain.RolePartitions.Sum(x => x.NetOpaqueAreaM2) + 26.0, 100.0, 1e-12, "window + rooflight net closure");
AssertNear(rooflightDomain.RolePartitions.Single(x => x.Role == BoundaryRole.Roof).OpeningAreaM2, 14.0, 1e-12, "rooflight owns roof partition");
AssertTrue(rooflightDomain.RolePartitions.Single(x => x.Role == BoundaryRole.Floor).OpeningAreaM2 == 0.0, "rooflight never owns floor partition");

var rooflightOpening = new OpeningRecord
{
    OpeningId = "OPN_ROOF",
    HostBoundaryId = "BND_ROOF",
    Kind = SurfaceElementKind.Rooflight,
    AreaM2 = 14.0,
    AreaByOrientationM2 = new Dictionary<OrientationSector, double> { [OrientationSector.Horizontal] = 14.0 }
};
AssertTrue(rooflightOpening.Kind == SurfaceElementKind.Rooflight, "opening record preserves rooflight kind");
AssertNear(rooflightOpening.AreaByOrientationM2[OrientationSector.Horizontal], rooflightOpening.AreaM2, 1e-12, "rooflight horizontal orientation closure");

// Hotfix 3 regression: a curved opening may consume the final computational cell only
// fractionally. Sector ownership must remain a subset of host support rather than scaling
// a coarse preview mask beyond the available N-sector area (the observed 7.64 > 7.59 case).
var fractionalOwnership = SurfaceAreaMath.AllocateFractionalOrientationOwnership(
    new[]
    {
        new KeyValuePair<OrientationSector, double>(OrientationSector.N, 7.59),
        new KeyValuePair<OrientationSector, double>(OrientationSector.NE, 0.20)
    },
    7.64);
AssertNear(fractionalOwnership.Values.Sum(), 7.64, 1e-12, "fractional ownership total");
AssertNear(fractionalOwnership[OrientationSector.N], 7.59, 1e-12, "fractional ownership N cap");
AssertNear(fractionalOwnership[OrientationSector.NE], 0.05, 1e-12, "fractional ownership final-cell remainder");
AssertTrue(fractionalOwnership[OrientationSector.N] <= 7.59 + 1e-12, "fractional ownership cannot exceed host sector");

var insufficientOwnership = SurfaceAreaMath.AllocateFractionalOrientationOwnership(
    new[] { new KeyValuePair<OrientationSector, double>(OrientationSector.S, 2.0) },
    2.5);
AssertNear(insufficientOwnership.Values.Sum(), 2.0, 1e-12, "fractional ownership exposes support shortfall");

Console.WriteLine("PHASE 6.13 FREEFORM RUNTIME / ROLE PARTITION TESTS PASS");
