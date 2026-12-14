using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;

static void Near(double a,double b,string message){if(Math.Abs(a-b)>1e-9) throw new Exception($"{message}: {a} != {b}");}

var settings=new BuildingCreatorSettings
{
    OrientationValues=new[]{0.40,0.30,0.20,0.10}
};
Near(settings.MaximumFacadeGlazing,1.0,"default facade cap");
if(settings.OrientationBandCount!=4) throw new Exception("band count must derive from values");
Near(settings.MinimumWallTiltDegrees,60.0,"default wall min tilt");
if(BoundaryRoleRules.ClassifyNormal(0.49, BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(60))!=BoundaryRole.Wall) throw new Exception("60° wall threshold failed");
if(BoundaryRoleRules.ClassifyNormal(0.51, BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(60))!=BoundaryRole.Roof) throw new Exception("upward roof rule failed");
if(BoundaryRoleRules.ClassifyNormal(-0.51, BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(60))!=BoundaryRole.Floor) throw new Exception("downward floor rule failed");
// CYLINDER FIX: authoring input cardinality must not control surface-normal resolution.
// A single scalar and 2/3/4 repeated scalars have identical 24-band local WWR fields.
foreach(double wwr in new[]{0.58,0.73,0.99,1.0})
{
    double[]? reference=null;
    foreach(int authorCount in new[]{1,2,3,4})
    {
        var cylindrical=new BuildingCreatorSettings
        {
            OrientationValues=Enumerable.Repeat(wwr,authorCount).ToArray()
        };
        if(cylindrical.OrientationBandCount!=authorCount) throw new Exception("authoring cardinality changed");
        if(cylindrical.ComputationalBandCount!=24) throw new Exception("cylinder must have 24 local azimuth bands");
        double[] field=cylindrical.ComputationalOrientationValues(false).ToArray();
        if(field.Length!=24) throw new Exception("incorrect WWR computational field length");
        foreach(double ratio in field) Near(ratio,wwr,"repeated WWR must be rotation-invariant");
        double[] localShares=cylindrical.ComputationalOrientationValues(true).ToArray();
        Near(localShares.Sum(),1.0,"distributed glazing ratio must sum to one");
        foreach(double share in localShares) Near(share,1.0/24.0,"equal GFR shares must be rotation-invariant");
        if(reference!=null)
            for(int i=0;i<24;i++) Near(field[i],reference[i],"single/repeated authoring mismatch");
        reference=field;
    }
}
// The input-count multiple preserves independent directional values and authoring azimuths.
var independent=new BuildingCreatorSettings{OrientationValues=new[]{0.4,0.3,0.2,0.1}};
if(independent.ComputationalBandCount!=24) throw new Exception("four direction sectors need sub-bands");
var expanded=independent.ComputationalOrientationValues(false);
Near(expanded[0],0.4,"north WWR");
Near(expanded[6],0.3,"east WWR");
Near(expanded[12],0.2,"south WWR");
Near(expanded[18],0.1,"west WWR");
Near(expanded[23],0.4,"north wrap WWR");
var gfrExpanded=independent.ComputationalOrientationValues(true);
Near(gfrExpanded.Sum(),1.0,"unequal expanded GFR shares normalize");
Near(gfrExpanded[0]/gfrExpanded[6],4.0/3.0,"WWR/GFR user direction weights preserved");

var direct=settings.NormalizedOrientationValues(false);
Near(direct[0],0.40,"direct N WWR"); Near(direct[1],0.30,"direct E WWR"); Near(direct[2],0.20,"direct S WWR"); Near(direct[3],0.10,"direct W WWR");
var normalizedShares=settings.NormalizedOrientationValues(true);
Near(normalizedShares.Sum(),1.0,"GFR shares normalize");
Near(WindowAuthoringMath.MissingFacadeWwrArea(100,0.40,15),25,"manual glazing deducted from facade target");
Near(WindowAuthoringMath.MissingFacadeWwrArea(100,0.20,25),0,"manual glazing can fully satisfy facade target");
Near(WindowAuthoringMath.MissingFacadeWwrArea(100,1.00,25),75,"WWR cap permits 100 percent total glazing");

var facades=new[]{
    new FacadeCapacity{BoundaryId="N",Orientation=OrientationSector.N,GrossAreaM2=100,ManualOpeningAreaM2=10,MaximumGlazingFraction=1.0},
    new FacadeCapacity{BoundaryId="S",Orientation=OrientationSector.S,GrossAreaM2=100,ManualOpeningAreaM2=5,MaximumGlazingFraction=1.0}
};
var allocation=WindowAllocationSolver.AllocateGlazingToFloorRatio(facades,60,new Dictionary<OrientationSector,double>{{OrientationSector.N,1},{OrientationSector.S,1}});
Near(allocation.RequestedAutomaticAreaM2,45,"manual glazing deducted from GFR total target");
Near(allocation.AllocatedAutomaticAreaM2,45,"GFR automatic target allocated");
// BMW Tower regression: a scalar 50 % FacadeWWR target is expanded into
// exactly 24 disjoint curved-wall computational sectors. It must not depend
// on how many earlier automatic-window previews were materialized.
var bmwCylinder = new BuildingCreatorSettings { OrientationValues = new[] { 0.50 } };
if (bmwCylinder.OrientationBandCount != 1 || bmwCylinder.ComputationalBandCount != 24)
    throw new Exception("BMW cylinder authoring/computational direction resolution mismatch");
double[] bmwBands = bmwCylinder.ComputationalOrientationValues(false).ToArray();
for (int band = 0; band < 24; band++)
{
    Near(bmwBands[band], 0.50, "BMW 50% WWR must be uniform in all curved sectors");
    // Representative local curved-wall sector, 12.10 m² gross (6.05 m² target).
    Near(WindowAuthoringMath.MissingFacadeWwrArea(12.10, bmwBands[band], 0), 6.05,
        "BMW local requested glazing must not lose area to prior automatic previews");
}
Near(bmwBands.Sum(), 12.0, "sum of 24 directional ratios; no normalization to a single sector");
Console.WriteLine("BUILDINGCREATOR WINDOW SEMANTICS TESTS PASS");
