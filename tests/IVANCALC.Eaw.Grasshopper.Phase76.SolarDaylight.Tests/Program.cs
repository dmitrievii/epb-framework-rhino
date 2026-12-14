using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52022;

int checks=0;
void Ok(bool c,string n){if(!c)throw new Exception("FAIL: "+n);checks++;}
void Near(double a,double b,double t,string n){if(Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a:R} != {b:R}");checks++;}

// Existing Window Construction is evolved additively: thermal owner stays ISO 10077, optional complete optical set feeds ISO 52022.
var wcDa=new GH_TestDataAccess()
    .WithInput(0,"Phase76 Window")
    .WithInput(1,"DOUBLE").WithInput(2,"LE_010").WithInput(3,16d).WithInput(4,"ARGON")
    .WithInput(5,"PVC_3_CHAMBER").WithInput(6,"WOOD_OR_PVC").WithInput(7,"THERMALLY_IMPROVED").WithInput(8,30d)
    .WithInput(9,"NONE").WithInput(10,"AVERAGE")
    .WithInput(12,3d)
    .WithInput(15,"CUSTOM").WithInput(16,.75).WithInput(17,.7).WithInput(18,.82)
    .WithInput(19,.70).WithInput(20,.70).WithInput(21,.12).WithInput(22,.12)
    .WithInput(23,.82).WithInput(24,.15).WithInput(25,.15);
new EawGeometryWindowConstructionComponent().TestSolve(wcDa);
var wc=(EawWindowConstructionGoo)wcDa.Data[0]!;
Ok(wc.Value.Data?.EpbThermalPerformance?.StandardId=="EN_ISO_10077_1","thermal owner remains ISO10077");
Ok(wc.Value.Data?.EpbSolarOpticalProperties is not null,"generic glazing optics materialized");
Near(wc.Value.Data!.EpbSolarOpticalProperties!.TotalSolarEnergyTransmittance,.75,0,"generic g retained");
Near(wc.Value.Data.EpbSolarOpticalProperties.Solar.ReflectanceBack,.12,0,"bidirectional solar property retained");
Ok(!((EawDiagnosticsGoo)wcDa.Data[1]!).Value.HasErrors,"complete glazing optical state diagnostics");

// Solar Protection keeps activation control separate from the physical M2-8 state.
var spDa=new GH_TestDataAccess()
    .WithInput(0,"Manual").WithInput(1,"CUSTOM").WithInput(2,.23)
    .WithInput(3,"EXTERNAL").WithInput(4,"PART1_SIMPLIFIED")
    .WithInput(5,.2).WithInput(6,.2).WithInput(7,.4).WithInput(8,.4)
    .WithInput(9,.2).WithInput(10,.2).WithInput(11,.4).WithInput(12,.4)
    .WithInput(13,0d).WithInput(14,.9).WithInput(15,.9);
new EawGeometrySolarProtectionComponent().TestSolve(spDa);
var sp=(EawSolarProtectionGoo)spDa.Data[0]!;
Ok(sp.Value.Data?.EpbOpticalState is not null,"physical protection state materialized");
Ok(sp.Value.Data!.EpbOpticalState!.Position==EpbSolarProtectionPosition.External,"physical position retained");
Ok(sp.Value.Data.RequestedGenericMethod==EpbSolarDaylightMethodKind.Iso52022Part1Simplified,"method request typed");
Ok(sp.Value.Data.CoreControlMode.ToString().Contains("Manual",StringComparison.OrdinalIgnoreCase),"control retained separately");

var p=Iso52022Part1Calculator.Calculate(wc.Value.Data.EpbSolarOpticalProperties!,sp.Value.Data.EpbOpticalState!);
Near(p.TotalSolarEnergyTransmittance,.22631578947368422,.006,"Part1 gTot through GH-authored contracts");
Ok(p.UseEligibility==EpbSolarDaylightUseEligibility.SimplifiedCoolingLoadApproximationOnly,"Part1 downstream-use guard");
Ok(p.StandardId=="EN_ISO_52022_1","M2-8 result owner");

// Incomplete optional tail data fails closed without corrupting the legacy/national fields.
var incompleteDa=new GH_TestDataAccess()
    .WithInput(0,"Incomplete").WithInput(1,"DOUBLE").WithInput(2,"LE_010").WithInput(3,16d).WithInput(4,"ARGON")
    .WithInput(5,"PVC_3_CHAMBER").WithInput(6,"WOOD_OR_PVC").WithInput(7,"THERMALLY_IMPROVED").WithInput(8,30d)
    .WithInput(9,"NONE").WithInput(10,"AVERAGE").WithInput(15,"B01").WithInput(17,.7)
    .WithInput(19,.7);
new EawGeometryWindowConstructionComponent().TestSolve(incompleteDa);
var incomplete=(EawWindowConstructionGoo)incompleteDa.Data[0]!;
Ok(incomplete.Value.Data?.EpbSolarOpticalProperties is null,"incomplete generic optics rejected");
Ok(((EawDiagnosticsGoo)incompleteDa.Data[1]!).Value.HasErrors,"incomplete generic optics fail closed");

var part3Da=new GH_TestDataAccess().WithInput(0,"None").WithInput(1,"NONE").WithInput(3,"INTERNAL").WithInput(4,"PART3_DETAILED");
new EawGeometrySolarProtectionComponent().TestSolve(part3Da);
var part3=(EawSolarProtectionGoo)part3Da.Data[0]!;
Ok(part3.Value.Data?.RequestedGenericMethod==EpbSolarDaylightMethodKind.Iso52022Part3Detailed,"Part3 request retained");
Ok(((EawDiagnosticsGoo)part3Da.Data[1]!).Value.Entries.Any(x=>x.Message.Contains("PART3_DETAILED",StringComparison.OrdinalIgnoreCase)),"Part3 simple-authoring boundary explained");

// Window combines the same objects in parallel: AT2025 declared gTot is preserved, generic Part 1 remains separately typed.
EawRhinoUnitContext.SetTestOverride(1.0, "Metres");
var zuDa=new GH_TestDataAccess().WithInput(0,"OFFICE"); new EawProfileZoneUseComponent().TestSolve(zuDa); var zu=(EawZoneUseGoo)zuDa.Data[0]!;
var zDa=new GH_TestDataAccess().WithInput(0,new object[]{new ZoneGeometryProxy(20,60,40,1,"Z76")}).WithInput(1,"Z76").WithInput(2,zu).WithInput(3,true).WithInput(4,true).WithInput(5,true).WithInput(6,"Medium");
new EawGeometryZoneComponent().TestSolve(zDa); var zone=(EawZoneGoo)zDa.Data[0]!;
var winDa=new GH_TestDataAccess().WithInput(0,new SurfaceGeometryProxy(2,0,-1,0,"W76")).WithInput(1,zone).WithInput(2,wc).WithInput(4,sp);
new EawGeometryWindowComponent().TestSolve(winDa); var win=(EawWindowGoo)winDa.Data[0]!;
Ok(win.Value.GenericSolarDaylightPerformance is not null,"Window stores parallel generic M2-8 result");
Near(win.Value.GenericSolarDaylightPerformance!.TotalSolarEnergyTransmittance,.22631578947368422,.006,"Window generic gTot");
Near(win.Value.CoreElement!.Shading.TotalSolarEnergyTransmittanceActivated!.Value,.23,0,"AT2025 declared gTot remains independent");
Ok(win.Value.GenericSolarDaylightPerformance.UseEligibility==EpbSolarDaylightUseEligibility.SimplifiedCoolingLoadApproximationOnly,"Window does not promote simplified gTot");
EawRhinoUnitContext.SetTestOverride(null);

Console.WriteLine($"GRASSHOPPER PHASE 7.6 SOLAR/DAYLIGHT TESTS PASS: {checks} checks");

sealed record ZoneGeometryProxy(double GrossFloorAreaDocumentUnitsSquared,double VolumeDocumentUnitsCubed,double BoundaryAreaDocumentUnitsSquared,int ConditionedStoreys,string GeometrySignature):IEawZoneGeometryProxy;
sealed record SurfaceGeometryProxy(double AreaDocumentUnitsSquared,double NormalX,double NormalY,double NormalZ,string GeometrySignature):IEawSurfaceGeometryProxy;
