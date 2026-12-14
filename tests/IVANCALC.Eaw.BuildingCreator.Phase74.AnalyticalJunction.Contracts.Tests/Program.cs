using IVANCALC.BuildingCreator.Core;
int p=0; void Ok(bool x,string n){if(!x)throw new Exception("FAIL: "+n);p++;}
var j=new AnalyticalJunctionRecord{JunctionId="J1",BuildingId="B1",Topology=AnalyticalJunctionTopologyKind.RoofWall,LengthM=12.3,ZoneIds=new[]{"Z1"},BoundaryIds=new[]{"W","R"},ReferenceDimensionBasis=AnalyticalDimensionBasisKind.External,GeometryBasis="exact analytical edge",GeometryConfidence=.95};
Ok(j.LengthM==12.3,"length"); Ok(j.Topology==AnalyticalJunctionTopologyKind.RoofWall,"topology"); Ok(j.ReferenceDimensionBasis==AnalyticalDimensionBasisKind.External,"dimension basis"); Ok(j.BoundaryIds.Count==2,"provenance");
var s=new BuildingModelSnapshot{AnalyticalJunctions=new[]{j}};
Ok(s.SchemaVersion=="1.4.0-alpha.1","schema"); Ok(s.ComponentVersion.Contains("phase7.4") || s.ComponentVersion.Contains("phase7.22-m2-geometry-closure"),"component version"); Ok(s.AnalyticalJunctions.Count==1,"snapshot junctions");
Ok(Enum.GetValues<AnalyticalJunctionTopologyKind>().Contains(AnalyticalJunctionTopologyKind.GroundFloorExternalWall),"ground topology");
Ok(Enum.GetValues<AnalyticalJunctionTopologyKind>().Contains(AnalyticalJunctionTopologyKind.OpeningExternalWall),"opening topology");
Ok(!s.ToString().Contains("null",StringComparison.OrdinalIgnoreCase),"snapshot tostring");
Console.WriteLine($"BuildingCreator Phase 7.4 analytical-junction contract tests PASS: {p} checks");
