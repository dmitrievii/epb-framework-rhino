using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Epb.Core.Building;

int checks=0;
void Ok(bool c,string n){if(!c)throw new Exception("FAIL: "+n);checks++;}
void Near(double a,double b,double t,string n){if(Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a} != {b}");checks++;}

var corner=new AnalyticalJunctionRecord{JunctionId="J-C",BuildingId="B",Topology=AnalyticalJunctionTopologyKind.ExternalCorner,LengthM=10,ReferenceDimensionBasis=AnalyticalDimensionBasisKind.External,GeometryBasis="exact",GeometryConfidence=1};
var da=new GH_TestDataAccess().WithInput(0,corner).WithInput(1,"EXTERNAL").WithInput(2,"C3");
new ThermalBridgeModelComponent().TestSolve(da);
Ok(da.Data[0] is EpbLinearThermalBridgePerformance,"bridge output");
var b=(EpbLinearThermalBridgePerformance)da.Data[0]!;
Near(b.LinearThermalTransmittanceWattsPerMetreKelvin,-.20,0,"signed C3 psi"); Near(b.ConductanceWattsPerKelvin,-2,1e-12,"signed Hpsi");
Ok(da.Data[1] is IEnumerable<string>,"candidate list output");

var reviewDa=new GH_TestDataAccess().WithInput(0,corner).WithInput(1,"EXTERNAL");
new ThermalBridgeModelComponent().TestSolve(reviewDa);
Ok(!reviewDa.Data.ContainsKey(0),"no exact detail not guessed");
Ok(((IEnumerable<string>)reviewDa.Data[1]!).Count()==8,"corner candidates count");

bool mismatch=false; try { new ThermalBridgeModelComponent().TestSolve(new GH_TestDataAccess().WithInput(0,corner).WithInput(1,"OVERALL_INTERNAL").WithInput(2,"C2")); } catch(InvalidOperationException){mismatch=true;}
Ok(mismatch,"dimension-system mismatch fails closed");
var oiDa=new GH_TestDataAccess().WithInput(0,corner).WithInput(1,"OVERALL_INTERNAL").WithInput(2,"C2").WithInput(4,9.5);
new ThermalBridgeModelComponent().TestSolve(oiDa);
var oi=(EpbLinearThermalBridgePerformance)oiDa.Data[0]!; Near(oi.LengthMetres,9.5,0,"length override"); Near(oi.LinearThermalTransmittanceWattsPerMetreKelvin,.10,0,"C2 oi psi");

var ground=new AnalyticalJunctionRecord{JunctionId="J-G",BuildingId="B",Topology=AnalyticalJunctionTopologyKind.GroundFloorExternalWall,LengthM=30,ReferenceDimensionBasis=AnalyticalDimensionBasisKind.External,GeometryBasis="ground perimeter",GeometryConfidence=1};
var gd=new GH_TestDataAccess().WithInput(0,ground).WithInput(1,"EXTERNAL").WithInput(2,"GF6"); new ThermalBridgeModelComponent().TestSolve(gd);
var gbridge=(EpbLinearThermalBridgePerformance)gd.Data[0]!;
var groundDa=new GH_TestDataAccess().WithInput(0,"SLAB_ON_GROUND").WithInput(3,"SAND_OR_GRAVEL").WithInput(6,.30).WithInput(7,gbridge).WithInput(8,"NONE");
new GroundModelComponent().TestSolve(groundDa);
Ok(groundDa.Data[0] is EpbGroundModelDefinition,"ground model output");
var gm=(EpbGroundModelDefinition)groundDa.Data[0]!; Ok(gm.WallFloorThermalBridge.SourceKind==EpbGroundThermalBridgeSourceKind.Iso14683,"ISO14683 -> ISO13370 typed bridge"); Near(gm.WallFloorThermalBridge.LinearThermalTransmittanceWattsPerMetreKelvin!.Value,.45,0,"GF6 external psi");

Console.WriteLine($"GRASSHOPPER PHASE 7.4 THERMAL BRIDGE TESTS PASS: {checks} checks");
