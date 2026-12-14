using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Iso52016;
using L=IVANCALC.Eaw.BuildingIntegration.ZoneLatentSurfaceCoupling;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Draft surface choices from the geometry contract, and exact verification against the prepared solver roster.</summary>
public static class SurfaceAuthoring
{
    public sealed record Choice(string ZoneId,string SurfaceId,double AreaM2);
    public static Choice[] Choices(BuildingModelSnapshot? model)
    {
        if(model is null)return [];
        var result=new List<Choice>();
        foreach(var zone in model.Zones)
        {
            var z=zone.ZoneId;var boundaries=model.Boundaries.Where(b=>b.ZoneId==z).ToArray();
            var elements=model.SurfaceElements.Where(e=>e.ZoneId==z&&e.Condition==BoundaryConditionKind.Outdoors&&e.AreaM2>1e-9&&e.Kind is SurfaceElementKind.OpaqueWall or SurfaceElementKind.OpaqueRoof or SurfaceElementKind.OpaqueFloor).ToArray();
            foreach(var e in elements.Where(e=>boundaries.Count(b=>b.BoundaryId==e.ParentBoundaryId&&b.ThermalTreatment==ThermalBoundaryTreatment.External)==1))result.Add(new(z,z+"/OP:"+e.SurfaceElementId,e.AreaM2));
            // Legacy boundary choices remain provisional: external raytracing has no legacy fallback.
            if(elements.Length==0)foreach(var b in boundaries.Where(b=>b.Condition==BoundaryConditionKind.Outdoors&&b.ThermalTreatment==ThermalBoundaryTreatment.External&&b.NetOpaqueAreaM2>1e-9))result.Add(new(z,z+"/OP:"+b.BoundaryId,b.NetOpaqueAreaM2));
            foreach(var b in boundaries.Where(b=>b.Condition==BoundaryConditionKind.Ground&&b.ThermalTreatment==ThermalBoundaryTreatment.GroundCoupled&&b.NetOpaqueAreaM2>1e-9))result.Add(new(z,z+"/GR:"+b.BoundaryId,b.NetOpaqueAreaM2));
            foreach(var o in model.Openings.Where(o=>o.ZoneId==z&&o.AreaM2>1e-9&&model.Boundaries.Count(b=>b.BoundaryId==o.HostBoundaryId&&b.Condition==BoundaryConditionKind.Outdoors&&b.ThermalTreatment==ThermalBoundaryTreatment.External)==1))result.Add(new(z,z+"/WIN:"+o.OpeningId,o.AreaM2));
        }
        var adjacent=model.Boundaries.Where(b=>b.Condition==BoundaryConditionKind.AdjacentZone&&b.ThermalTreatment==ThermalBoundaryTreatment.CoupledToAdjacentZone);
        foreach(var g in adjacent.GroupBy(b=>string.IsNullOrWhiteSpace(b.PairId)?(string.CompareOrdinal(b.ZoneId,b.AdjacentZoneId)<=0?$"PAIR_{b.ZoneId}_{b.AdjacentZoneId}":$"PAIR_{b.AdjacentZoneId}_{b.ZoneId}"):b.PairId,StringComparer.Ordinal))
        {
            var sides=g.OrderBy(b=>b.ZoneId,StringComparer.Ordinal).ToArray();if(sides.Length!=2)continue;
            var a=sides[0];var b=sides[1];if(a.ZoneId==b.ZoneId||a.AdjacentZoneId!=b.ZoneId||b.AdjacentZoneId!=a.ZoneId||a.NetOpaqueAreaM2<=1e-9||Math.Abs(a.NetOpaqueAreaM2-b.NetOpaqueAreaM2)>1e-8*Math.Max(1,a.NetOpaqueAreaM2))continue;
            result.Add(new(a.ZoneId,g.Key+"/A",a.NetOpaqueAreaM2));result.Add(new(b.ZoneId,g.Key+"/B",b.NetOpaqueAreaM2));
        }
        return result.Where(c=>double.IsFinite(c.AreaM2)).GroupBy(c=>c.SurfaceId,StringComparer.Ordinal).Where(g=>g.Count()==1).Select(g=>g.Single()).OrderBy(c=>c.ZoneId,StringComparer.Ordinal).ThenBy(c=>c.SurfaceId,StringComparer.Ordinal).ToArray();
    }
    public static void ValidatePrepared(IReadOnlyList<L.SurfaceModel>? surfaces,IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<Iso52016SharedInterzoneNetwork.Wall> walls)
    {
        if(surfaces is null||surfaces.Count==0)return;
        var faces=zones.SelectMany(z=>z.Elements.Where(e=>e.Kind!=Iso52016ElementKind.OpaqueInterzone).Select(e=>new Choice(z.Zone.ZoneId,z.Zone.ZoneId+"/"+e.ElementId,e.AreaSquareMetres))).Concat(walls.SelectMany(w=>new[]{new Choice(w.ZoneA,w.PhysicalWallId+"/A",w.AreaSquareMetres),new Choice(w.ZoneB,w.PhysicalWallId+"/B",w.AreaSquareMetres)})).ToArray();
        foreach(var s in surfaces)
        {
            var match=faces.Where(f=>f.ZoneId==s.ZoneId&&f.SurfaceId==s.SurfaceId).ToArray();
            if(match.Length!=1||!double.IsFinite(s.AreaM2)||Math.Abs(match[0].AreaM2-s.AreaM2)>1e-8*Math.Max(1,match[0].AreaM2))throw new InvalidOperationException("E5B3-HOLD: Prepared thermal surface owner/area mismatch: "+s.SurfaceId);
        }
    }
}
