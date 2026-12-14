using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

int checks=0;
void Ok(bool c,string n){if(!c)throw new Exception("FAIL: "+n);checks++;}
void Near(double a,double b,double t,string n){if(Math.Abs(a-b)>t)throw new Exception($"FAIL {n}: {a:R} != {b:R}");checks++;}

var layerDa=new GH_TestDataAccess().WithInput(0,"Concrete").WithInput(1,.2).WithInput(2,1.8).WithInput(3,2400d).WithInput(4,1000d);
new EawGeometryMaterialLayerComponent().TestSolve(layerDa);
var layer=(EawMaterialLayerGoo)layerDa.Data[0]!;
var conDa=new GH_TestDataAccess().WithInput(0,"Dynamic Wall").WithInput(1,"Wall").WithInput(2,new object[]{layer});
new EawGeometryOpaqueConstructionComponent().TestSolve(conDa);
var con=(EawOpaqueConstructionGoo)conDa.Data[0]!;
Ok(con.Value.Data?.EpbConstruction is not null,"opaque construction retains EPB physical layers");
var epbMat=(EpbMaterialLayer)con.Value.Data!.EpbConstruction!.Layers.Single();
Near(epbMat.DynamicProperty!.DensityKilogramsPerCubicMetre,2400,0,"rho preserved"); Near(epbMat.DynamicProperty!.SpecificHeatCapacityJoulesPerKilogramKelvin,1000,0,"c preserved");

var dynDa=new GH_TestDataAccess().WithInput(0,con).WithInput(1,"ONE_DAY").WithInput(3,"ENVELOPE").WithInput(4,"HORIZONTAL").WithInput(6,"FULL_MATRIX");
new DynamicConstructionComponent().TestSolve(dynDa);
Ok(dynDa.Data[0] is EpbDynamicThermalPerformance,"dynamic output");
var dyn=(EpbDynamicThermalPerformance)dynDa.Data[0]!;
Near(dyn.ArealHeatCapacitySide1JoulesPerSquareMetreKelvin,86167.70938339985,2e-7,"Annex I concrete kappa");
Ok(dyn.TimeShiftSourceIssueStatus==EpbDynamicSourceIssueStatus.SourceAmbiguity,"Formula26 issue retained");
Ok(((string)dynDa.Data[5]!).Contains("not the timestep",StringComparison.OrdinalIgnoreCase),"property-period semantics explicit in report");

// Annex-C effective-thickness inputs were intentionally removed from the public GH component during UI normalization.
// The method remains source-preserved in the ISO 13786 core API and is covered by IVANCALC.Epb.Iso13786.Tests.
var dynComponent=new DynamicConstructionComponent();
Ok(dynComponent.Params.Input.Count==6,"public Dynamic Construction exposes only the full-matrix route");
Ok(dynComponent.Params.Input.All(x=>!x.Name.Contains("Annex",StringComparison.OrdinalIgnoreCase)),"Annex C is not exposed as a routine GH input");

// Missing rho/c remains acceptable for ISO 6946 but must fail closed for ISO 13786.
var layerNoMassDa=new GH_TestDataAccess().WithInput(0,"Insulation").WithInput(1,.1).WithInput(2,.04);
new EawGeometryMaterialLayerComponent().TestSolve(layerNoMassDa);
var layerNoMass=(EawMaterialLayerGoo)layerNoMassDa.Data[0]!;
var conNoMassDa=new GH_TestDataAccess().WithInput(0,"No Mass Data").WithInput(1,"Wall").WithInput(2,new object[]{layerNoMass}); new EawGeometryOpaqueConstructionComponent().TestSolve(conNoMassDa);
var conNoMass=(EawOpaqueConstructionGoo)conNoMassDa.Data[0]!;
bool failed=false; try { new DynamicConstructionComponent().TestSolve(new GH_TestDataAccess().WithInput(0,conNoMass).WithInput(1,"ONE_DAY").WithInput(3,"ENVELOPE").WithInput(4,"HORIZONTAL").WithInput(6,"FULL_MATRIX")); } catch(InvalidOperationException){failed=true;}
Ok(failed,"missing rho/c fail closed only at dynamic route");

// Custom period is a property period and does not change AT2025 timestep semantics.
var customDa=new GH_TestDataAccess().WithInput(0,con).WithInput(1,"CUSTOM").WithInput(2,12d).WithInput(3,"ENVELOPE").WithInput(4,"HORIZONTAL").WithInput(6,"FULL_MATRIX"); new DynamicConstructionComponent().TestSolve(customDa);
var custom=(EpbDynamicThermalPerformance)customDa.Data[0]!; Near(custom.PeriodSeconds,43200,0,"custom 12h property period");

Console.WriteLine($"GRASSHOPPER PHASE 7.5 DYNAMIC CONSTRUCTION TESTS PASS: {checks} checks");
