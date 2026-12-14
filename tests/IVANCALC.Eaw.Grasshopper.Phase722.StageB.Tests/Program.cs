using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Core.Building;

var fail=new List<string>(); var checks=0;
void Check(bool ok,string name,string detail=""){checks++; if(!ok) fail.Add($"FAIL {name}: {detail}"); else Console.WriteLine($"PASS {name}");}
void Close(double a,double b,double tol,string name)=>Check(Math.Abs(a-b)<=tol,name,$"{a} vs {b}");

Check(MaterialLibrary.Materials.Count==341,"material library 341 rows",MaterialLibrary.Materials.Count.ToString());
Check(MaterialLibrary.Categories.Count==26,"material library 26 declared categories",MaterialLibrary.Categories.Count.ToString());
var c=MaterialLibrary.Resolve("builtin.eniso10456.concrete.medium.density.2000");
Close(c.ConductivityWattsPerMetreKelvin,1.35,1e-12,"concrete lambda");
Close(c.MuDry??double.NaN,100,1e-12,"concrete mu dry retained");
Close(c.MuWet??double.NaN,60,1e-12,"concrete mu wet retained");
var ice=MaterialLibrary.Resolve("builtin.eniso10456.ice.at.0.c");
Check(ice.Mu is null && ice.MuDry is null && ice.MuWet is null,"missing moisture stays null");
var layer=MaterialLibrary.CreateLayer(c.Id,0.20);
Check(layer.Data?.ProjectSnapshotOf==c.Id,"material immutable snapshot id");
Check(layer.Data?.LibraryVersion==MaterialLibrary.LibraryVersion,"material library version retained");

Close(Iso52016OpaqueAuthoringFallback.ResolveArealHeatCapacity(Iso52016OpaqueHeatCapacityClass.Heavy)!.Value,175000,1e-12,"Table B.14 Heavy = 175 kJ/m2K");
var uonly=OpaqueConstructionFactory.Create("U-only",Array.Empty<IVANCALC.Eaw.Grasshopper.Goo.EawMaterialLayerData>(),0.20,"HEAVY","I","INTERMEDIATE",out var udiag);
Check(!uonly.IsPlaceholder,"U-only construction resolves");
Check(uonly.Data?.EpbConstruction is null,"U-only does not fabricate layers");
Check(uonly.Data?.SupportsIso52016HourlyOpaqueRoute==true,"U-only + C class + distribution supports hourly opaque route");
Close(uonly.Data?.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin??double.NaN,175000,1e-9,"U-only resolved kappa");
Check(!udiag.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase)),"U-only diagnostics contain no error",string.Join(" | ",udiag.Select(x=>x.Message)));
Check(uonly.Data?.SurfaceColourClass==EawSurfaceColourClass.Intermediate && Math.Abs((uonly.Data?.SolarAbsorptance??0)-0.60)<1e-12,"U-only Surface Colour INTERMEDIATE alpha_sol=0.60");
var blackRejected=false; try{OpaqueConstructionFactory.Create("bad",Array.Empty<IVANCALC.Eaw.Grasshopper.Goo.EawMaterialLayerData>(),0.20,"HEAVY","I","BLACK",out _);}catch(ArgumentOutOfRangeException){blackRejected=true;}
Check(blackRejected,"BLACK is not a valid Surface Colour token");
var emptyModel=new BuildingModelSnapshot{ModelId="U_ONLY_ASSIGNMENT",IsValid=true};
var assignDa=new GH_TestDataAccess().WithInput(0,emptyModel).WithInput(1,uonly).WithInput(2,uonly).WithInput(3,uonly);
new ConstructionAssignmentComponent().TestSolve(assignDa);
Check(assignDa.Data.TryGetValue(0,out var assignedRaw) && assignedRaw is EawConstructionAssignment assigned && !assigned.Diagnostics.Any(x=>x.Contains("layer-based",StringComparison.OrdinalIgnoreCase)&&x.StartsWith("ERROR",StringComparison.OrdinalIgnoreCase)),"Construction Assignment accepts declared-U opaque construction without physical layers");

var win=WindowConstructionFactory.Create("B01","B01","PVC_3_CHAMBER","THERMALLY_IMPROVED",1.20,1.50,0.10,null,null,null,null,null,null,null,null,out var wdiag);
Check(!win.IsPlaceholder,"B01 window resolves");
Check(win.Data?.GlazingAuthoringMode=="CATALOG","B01 one catalogue glazing owner");
Check((win.Data?.GlazingAreaSquareMetres??0)>0 && (win.Data?.FrameAreaSquareMetres??0)>0 && (win.Data?.GlassEdgeLengthMetres??0)>0,"actual window geometry derives Ag/Af/lg");
var fg=(win.Data?.GlazingAreaSquareMetres??0)/((win.Data?.GlazingAreaSquareMetres??0)+(win.Data?.FrameAreaSquareMetres??0));
Close(win.Data?.EffectiveGlazingFraction??double.NaN,fg,1e-12,"Fg geometry-derived");
Check(!wdiag.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase)),"B01 diagnostics contain no error",string.Join(" | ",wdiag.Select(x=>x.Message)));

var presetWallToken=OpaquePresetLibrary.ForRole(EawConstructionRole.ExternalWall)[1].Token;
var presetDa=new GH_TestDataAccess().WithInput(0,emptyModel).WithInput(1,presetWallToken).WithInput(2,OpaquePresetLibrary.ForRole(EawConstructionRole.Roof)[1].Token).WithInput(3,OpaquePresetLibrary.ForRole(EawConstructionRole.GroundFloor)[1].Token);
new ConstructionSetComponent().TestSolve(presetDa);
Check(presetDa.Data.TryGetValue(0,out var presetRaw)&&presetRaw is EawConstructionAssignment presetAssignment&&presetAssignment.TryGetOpaque(EawConstructionRole.ExternalWall,out var pw)&&Math.Abs(pw.ThermalPerformance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin-0.25)<1e-12,"Construction Set accepts role-specific opaque preset tokens");
if(presetRaw is EawConstructionAssignment presetAssignment2 && presetAssignment2.TryGetOpaque(EawConstructionRole.ExternalWall,out var presetWall))
    Check(Math.Abs((presetWall.NominalThicknessMetres??0)-0.30)<1e-12 && presetWall.NominalThicknessSource.Contains("PROJECT_PRESET_GEOMETRY_DEFAULT",StringComparison.Ordinal),"compact wall preset carries explicit nominal geometry thickness for Ground Audit",$"d={presetWall.NominalThicknessMetres}; source={presetWall.NominalThicknessSource}");
Check(OpaquePresetLibrary.ForRole(EawConstructionRole.ExternalWall).All(x=>x.Label.Contains("U",StringComparison.Ordinal)&&x.Label.Contains("C",StringComparison.Ordinal)),"Opaque preset labels expose U and C");

var triple=WindowConstructionFactory.Create("Triple","CUSTOM","PVC_3_CHAMBER","THERMALLY_IMPROVED",null,null,0.08,null,"TRIPLE","LE_010",12,"ARGON",null,null,null,out var tripleDiag);
Check(!triple.IsPlaceholder && !tripleDiag.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase)),"CUSTOM triple 4-12-4-12-4 argon resolves",string.Join(" | ",tripleDiag.Select(x=>x.Message)));
Close(triple.Data?.SolarEnergyTransmittance??double.NaN,0.50,1e-12,"CUSTOM triple receives explicit ISO52016 informative g fallback");
var tripleDefaultGap=WindowConstructionFactory.Create("Triple default gap","CUSTOM","PVC_3_CHAMBER","THERMALLY_IMPROVED",null,null,0.08,null,"TRIPLE","LE_010",null,"ARGON",null,null,null,out var tripleDefaultGapDiag);
Check(!tripleDefaultGap.IsPlaceholder && !tripleDefaultGapDiag.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase)),"CUSTOM triple defaults to an exact supported 12 mm gas gap",string.Join(" | ",tripleDefaultGapDiag.Select(x=>x.Message)));
var uncoated=WindowConstructionFactory.Create("Uncoated","CUSTOM","PVC_3_CHAMBER","THERMALLY_IMPROVED",null,null,0.08,null,"DOUBLE","UNCOATED_089",16,"ARGON",null,null,null,out var uncoatedDiag);
Check(!uncoatedDiag.Any(x=>x.Message.Contains("Use NORMAL",StringComparison.OrdinalIgnoreCase)),"UNCOATED_089 accepted by emissivity mapper",string.Join(" | ",uncoatedDiag.Select(x=>x.Message)));
var pur=WindowConstructionFactory.Create("PUR","G02","PUR_METAL_CORE","THERMALLY_IMPROVED",null,null,null,null,null,null,null,null,null,null,null,out var purDiag);
Check(!pur.IsPlaceholder && !purDiag.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase)),"PUR frame falls back to Eq2 reference geometry when Annex-H cell is absent",string.Join(" | ",purDiag.Select(x=>x.Message)));
Check(purDiag.Any(x=>x.Code=="EAW-STGB-WIN-10077-REF")||!purDiag.Any(x=>x.Message.Contains("No exact Annex-H",StringComparison.OrdinalIgnoreCase)),"PUR route never interpolates missing Annex-H cell");

var windowComponent=new WindowConstructionComponent();
Check(windowComponent.Params.Input[0].Name=="Glazing Type","Window Glazing Type first input");
Check(!windowComponent.Params.Input.Any(p=>p.Name.Contains("Psi",StringComparison.OrdinalIgnoreCase)||p.NickName.Contains("ψ",StringComparison.OrdinalIgnoreCase)),"Window exposes no psi_g input");
var catalogInputs=WindowConstructionComponent.InputNamesForMode("B01");
var customDoubleInputs=WindowConstructionComponent.InputNamesForMode("CUSTOM","DOUBLE");
var customSingleInputs=WindowConstructionComponent.InputNamesForMode("CUSTOM","SINGLE");
var overrideInputs=WindowConstructionComponent.InputNamesForMode("OVERRIDE");
Check(!catalogInputs.Contains("Width")&&!catalogInputs.Contains("Height")&&!customDoubleInputs.Contains("Width")&&!customDoubleInputs.Contains("Height"),"Window Construction removes W/H from all schemas");
Check(WindowConstructionComponent.SupportedGasGapsForThermal("TRIPLE").SequenceEqual(new[]{6,8,12})&&WindowConstructionComponent.SupportedGasGapsForThermal("DOUBLE").SequenceEqual(new[]{6,8,12,16,20}),"Gas Gap Value List exposes exact supported gaps only");
Check(!catalogInputs.Any(x=>x.Contains("Override",StringComparison.Ordinal)&&x!="Optical Override") && !catalogInputs.Contains("Thermal Glazing"),"Window catalog mode removes Custom/Override ports");
Check(customDoubleInputs.Contains("Thermal Glazing")&&customDoubleInputs.Contains("Gas Gap")&&customDoubleInputs.Contains("Gas")&&!customDoubleInputs.Contains("Uw Override"),"Window CUSTOM double exposes physical glazing ports only");
Check(customSingleInputs.Contains("Thermal Glazing")&&!customSingleInputs.Contains("Gas Gap")&&!customSingleInputs.Contains("Gas"),"Window CUSTOM single removes gas-gap ports");
Check(overrideInputs.Contains("Uw Override")&&overrideInputs.Contains("Uf Override")&&overrideInputs.Contains("Ug Override")&&!overrideInputs.Contains("Thermal Glazing"),"Window OVERRIDE exposes declared U ports only");
var opaqueComponent=new OpaqueConstructionComponent();
Check(!opaqueComponent.Params.Input.Any(p=>p.Name=="Type"),"Opaque Construction has no Type input");
Check(opaqueComponent.Params.Input.Any(p=>p.Name=="C Class"),"Opaque Construction exposes C Class");
var indoor=new IndoorConditionsComponent();
Check(!indoor.Params.Input.Any(p=>p.Name.Contains("Floor Area",StringComparison.OrdinalIgnoreCase)||p.Name.Equals("Persons",StringComparison.OrdinalIgnoreCase)),"Indoor Conditions has no area/person absolute inputs");
var light=new LightingComponent();
Check(!light.Params.Input.Any(p=>p.Name=="Zone"||p.Name=="Area Share"),"Lighting definition is zone-independent");
var cs=new ConstructionSetComponent();
Check(cs.Params.Input.Count(p=>p.Name.Contains("Thermal Bridges",StringComparison.OrdinalIgnoreCase))==1,"Construction Set has one unified thermal-bridge override input");
var fixedShading=new FixedShadingComponent();
Check(fixedShading.Params.Input.Count==1 && fixedShading.Params.Input[0].Name=="Elements","Fixed Shading is collector");
var sideFinComponent=new SideFinComponent();
var bilateralDa=new GH_TestDataAccess().WithInput(0,"LEFT+RIGHT").WithInput(1,1.0).WithInput(2,0.0).WithInput(3,0.0).WithInput(4,0.0);
sideFinComponent.TestSolve(bilateralDa);
Check(bilateralDa.Data.TryGetValue(0,out var bilateralRaw)&&bilateralRaw is EawFixedShadingElementData bilateralCheck&&bilateralCheck.Side=="LEFT+RIGHT","Side Fin accepts LEFT+RIGHT as one bilateral authoring element");
var leftDa=new GH_TestDataAccess().WithInput(0,"LEFT").WithInput(1,1.0).WithInput(2,0.0).WithInput(3,0.0).WithInput(4,0.0);
sideFinComponent.TestSolve(leftDa);
var left=(EawFixedShadingElementData)leftDa.Data[0]!;
var bilateralElement=(EawFixedShadingElementData)bilateralDa.Data[0]!;
var overDa=new GH_TestDataAccess().WithInput(0,1.0).WithInput(1,0.5).WithInput(2,0.0).WithInput(3,0.0);
new OverhangComponent().TestSolve(overDa);
var obstacleDa=new GH_TestDataAccess().WithInput(0,2.0).WithInput(1,0.0).WithInput(2,2.0).WithInput(3,2.0).WithInput(4,0.0);
new ShadingObstacleComponent().TestSolve(obstacleDa);
var windowRef=new EawWindowReference("M","O1","Window","B","Z","S",0,"BOUND","SURF",2.0,90.0,180.0,false){WidthMetres=1.0,HeightMetres=2.0};
var geometryShade=new EawFixedShadingData("PHYSICAL_GEOMETRY",0,0,0,1,1)
{
    PhysicalElements=new[]{(EawFixedShadingElementData)overDa.Data[0]!,bilateralElement,(EawFixedShadingElementData)obstacleDa.Data[0]!},
    NormativeFactorResolutionReady=false,FactorResolutionStatus="RESOLVE_PER_OPENING_B8110_TABLE12_14",
};
var geometryResolved=FixedShadingFactorResolver.Resolve(geometryShade,windowRef);
Check(geometryResolved.HorizonAngleDegrees>0 && geometryResolved.OverhangAngleDegrees>30 && geometryResolved.SideFinAngleDegrees>30,"Fixed Shading resolves physical geometry to non-zero obstruction angles",geometryResolved.Source);
Check(geometryResolved.FixedShadingFactorHeating is >0 and <1 && geometryResolved.FixedShadingFactorCooling is >0 and <1,"Fixed Shading resolves obstruction angles through B8110 Tables 12-14",$"Fs,h={geometryResolved.FixedShadingFactorHeating}; Fs,c={geometryResolved.FixedShadingFactorCooling}");
Check(geometryResolved.Diagnostics.Any(x=>x.Contains("LEFT+RIGHT",StringComparison.Ordinal)),"bilateral side fin documents one governing Table-14 angle");
var leftShade=geometryShade with { PhysicalElements=new[]{(EawFixedShadingElementData)overDa.Data[0]!,left,(EawFixedShadingElementData)obstacleDa.Data[0]!} };
var leftResolved=FixedShadingFactorResolver.Resolve(leftShade,windowRef);
Close(geometryResolved.FixedShadingFactorHeating,leftResolved.FixedShadingFactorHeating,1e-12,"LEFT+RIGHT does not square Table-14 heating factor");
Close(geometryResolved.FixedShadingFactorCooling,leftResolved.FixedShadingFactorCooling,1e-12,"LEFT+RIGHT does not square Table-14 cooling factor");
// Public authoring chain regression: parametric finite geometry must survive Overhang/Side Fin -> Fixed Shading -> Window Override -> Construction Assignment.
var publicModel=new BuildingModelSnapshot{ModelId="M",IsValid=true,Openings=new[]{new OpeningRecord{OpeningId="O1",BuildingId="B",ZoneId="Z",StoreyId="S",HostBoundaryId="BOUND",SurfaceElementId="SURF",AreaM2=2.0,WidthM=1.0,HeightM=2.0,TiltDegrees=90,AzimuthDegrees=180}}};
var publicOhDa=new GH_TestDataAccess().WithInput(0,1.2).WithInput(1,0.1).WithInput(2,1.1).WithInput(3,0.7);new OverhangComponent().TestSolve(publicOhDa);
var publicFinDa=new GH_TestDataAccess().WithInput(0,"RIGHT").WithInput(1,1.4).WithInput(2,0.05).WithInput(3,0.8).WithInput(4,0.6);new SideFinComponent().TestSolve(publicFinDa);
var collectorDa=new GH_TestDataAccess().WithInput(0,new object[]{publicOhDa.Data[0]!,publicFinDa.Data[0]!});new FixedShadingComponent().TestSolve(collectorDa);
var publicFixed=(EawFixedShading)collectorDa.Data[0]!;
var publicSet=new EawWindowSet("public set","fp",false){ModelId="M",Name="All",OpeningIds=new[]{"O1"},Windows=new[]{windowRef}};
var publicOverride=new EawWindowOverride("public override","fp2",false){Target=publicSet,FixedShading=publicFixed,Priority=10,Enabled=true};
var publicCsDa=new GH_TestDataAccess().WithInput(0,publicModel).WithInput(1,uonly).WithInput(2,uonly).WithInput(3,uonly).WithInput(9,win).WithInput(13,new object[]{publicOverride});
new ConstructionSetComponent().TestSolve(publicCsDa);
Check(publicCsDa.Data.TryGetValue(0,out var publicAssignRaw)&&publicAssignRaw is EawConstructionAssignment publicAssign&&publicAssign.WindowOverride("O1") is { } publicWindowOverride&&
      publicWindowOverride.FixedShadingGeometry.Any(x=>x.Kind=="Overhang"&&Math.Abs((x.Extension1Metres??0)-1.1)<1e-12&&Math.Abs((x.Extension2Metres??0)-0.7)<1e-12)&&
      publicWindowOverride.FixedShadingGeometry.Any(x=>x.Kind=="SideFin"&&x.Side=="RIGHT"&&Math.Abs((x.Extension1Metres??0)-0.8)<1e-12&&Math.Abs((x.Extension2Metres??0)-0.6)<1e-12),
    "public Fixed Shading chain preserves Overhang Left/Right and Side Fin Side/Top/Bottom geometry into Construction Assignment");
var solar=new SolarProtectionComponent();
Check(!solar.Params.Input.Any(p=>p.Name=="Position"),"Solar Protection preset has no contradictory Position input");
var solarPresetDa=new GH_TestDataAccess().WithInput(0,"INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3");
solar.TestSolve(solarPresetDa);
solarPresetDa.Data.TryGetValue(0,out var solarPresetRaw);
var solarPreset=solarPresetRaw as EawSolarProtection;
Check(solarPreset?.Data?.Control=="AUTOMATIC" && solarPreset.Data.Type=="INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3",
    "non-NONE Solar Protection type defaults Monthly Control to AUTOMATIC");
Check(solarPreset?.Data?.HourlyControl==EawSimpleSolarProtectionReferenceControl.Irradiance,
    "Solar Protection defaults direct Hourly Control to ISO reference irradiance hysteresis",solarPreset?.Data?.HourlyControl??"null");
Check(solar.Params.Input.Any(p=>p.Name=="Override") && solar.Params.Input.Any(p=>p.Name=="Deprecated Compatibility State") && solar.Params.Input.Any(p=>p.Name=="Hourly Control"),
    "Solar Protection public contract exposes Override + Hourly Control while retaining deprecated serialization socket");
Check(B8110PublicSolarProtectionCatalog.TryResolve("INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3",0.60,out var solarPresetResolved,out _) &&
      Math.Abs(solarPresetResolved.TotalSolarEnergyTransmittance-0.30)<1e-12,
    "source-backed B8110 Solar Protection preset resolves gTot for ordinary glazing");

// Repair16 regression: standard-workflow Solar Protection is a building-wide Construction Set default.
// It must not require Window Manager authoring, and explicit per-window Solar Protection remains the exception layer.
var globalSolarDa=new GH_TestDataAccess().WithInput(0,"EXTERNAL_SHUTTER").WithInput(1,"AUTOMATIC").WithInput(3,1).WithInput(5,"ISO_REFERENCE_IRRADIANCE");
solar.TestSolve(globalSolarDa);
Check(globalSolarDa.Data.TryGetValue(0,out var globalSolarRaw)&&globalSolarRaw is EawSolarProtection globalSolar&&
      globalSolar.Data?.Type=="EXTERNAL_SHUTTER"&&globalSolar.Data.ReflectionClass==1&&globalSolar.Data.ClosureState=="CLOSED",
    "Repair16 standard Solar Protection authors external shutter / closed / RC1");
Check(globalSolarDa.Data.TryGetValue(1,out var globalSolarReportRaw)&&globalSolarReportRaw is string globalSolarReport&&
      globalSolarReport.Contains("Active configuration: CLOSED",StringComparison.Ordinal)&&
      globalSolarReport.Contains("Reflection class: 1",StringComparison.Ordinal)&&
      globalSolarReport.Contains("g_tot(Uw≤1.5)",StringComparison.Ordinal)&&
      globalSolarReport.Contains("RC1:",StringComparison.Ordinal)&&globalSolarReport.Contains("RC4:",StringComparison.Ordinal),
    "Repair16 Solar Protection report exposes active configuration, reflection class and tabulated gTot properties");
var globalProtectionCsDa=new GH_TestDataAccess().WithInput(0,publicModel).WithInput(1,uonly).WithInput(2,uonly).WithInput(3,uonly).WithInput(9,win).WithInput(15,globalSolarRaw);
new ConstructionSetComponent().TestSolve(globalProtectionCsDa);
double? globalG=null;string? globalType=null;string? globalSource=null;
if(globalProtectionCsDa.Data.TryGetValue(0,out var globalAssignRaw)&&globalAssignRaw is EawConstructionAssignment globalAssign&&globalAssign.WindowOverride("O1") is { } globalWindowOverride)
{
    globalG=globalWindowOverride.ActivatedSolarEnergyTransmittance;
    globalType=globalWindowOverride.SolarProtectionType;
    globalSource=globalWindowOverride.Source;
}
double? expectedGlobalG=null;string? expectedGlobalReason=null;
if(globalSolarRaw is EawSolarProtection globalSolarForResolution)
{
    if(SolarProtectionRuntime.TryResolve(globalSolarForResolution.Data!,win.Data!,out var expectedGlobalProtection,out var globalResolutionReason))
        expectedGlobalG=expectedGlobalProtection.TotalSolarEnergyTransmittance;
    else expectedGlobalReason=globalResolutionReason;
}
else expectedGlobalReason="Solar Protection output missing";
Check(expectedGlobalG is { }&&globalG is { }&&Math.Abs(globalG.Value-expectedGlobalG.Value)<1e-12&&globalType=="EXTERNAL_SHUTTER"&&
      (globalSource?.Contains("GLOBAL_DEFAULT_SOLAR_PROTECTION",StringComparison.Ordinal)??false),
    "Repair16 global Default Solar Protection applies to all unaddressed windows without Window Manager",
    $"gTot={globalG?.ToString("R")??"null"}; expected={expectedGlobalG?.ToString("R")??expectedGlobalReason??"unresolved"}; type={globalType??"null"}; source={globalSource??"null"}");
var internalProtectionOverride=new EawWindowOverride("internal solar", "sp-int", false){Target=publicSet,SolarProtection=solarPreset!,Priority=20,Enabled=true};
var internalProtectionCsDa=new GH_TestDataAccess().WithInput(0,publicModel).WithInput(1,uonly).WithInput(2,uonly).WithInput(3,uonly).WithInput(9,win).WithInput(13,new object[]{internalProtectionOverride});
new ConstructionSetComponent().TestSolve(internalProtectionCsDa);
double? internalG=null;
if(internalProtectionCsDa.Data.TryGetValue(0,out var internalAssignRaw)&&internalAssignRaw is EawConstructionAssignment internalAssign)
    internalG=internalAssign.WindowOverride("O1")?.ActivatedSolarEnergyTransmittance;
Check(internalG is { } && Math.Abs(internalG.Value-0.30)<1e-12,
    "internal Solar Protection materializes active gTot into Construction Assignment",$"gTot={internalG?.ToString("R")??"null"}");
var precedenceCsDa=new GH_TestDataAccess().WithInput(0,publicModel).WithInput(1,uonly).WithInput(2,uonly).WithInput(3,uonly).WithInput(9,win).WithInput(13,new object[]{internalProtectionOverride}).WithInput(15,globalSolarRaw);
new ConstructionSetComponent().TestSolve(precedenceCsDa);
double? precedenceG=null;string? precedenceType=null;string? precedenceSource=null;
if(precedenceCsDa.Data.TryGetValue(0,out var precedenceAssignRaw)&&precedenceAssignRaw is EawConstructionAssignment precedenceAssign&&precedenceAssign.WindowOverride("O1") is { } precedenceOverride)
{
    precedenceG=precedenceOverride.ActivatedSolarEnergyTransmittance;
    precedenceType=precedenceOverride.SolarProtectionType;
    precedenceSource=precedenceOverride.Source;
}
Check(precedenceG is { }&&Math.Abs(precedenceG.Value-0.30)<1e-12&&precedenceType=="INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3"&&
      !(precedenceSource?.Contains("GLOBAL_DEFAULT_SOLAR_PROTECTION",StringComparison.Ordinal)??false),
    "Repair16 explicit Window Override Solar Protection supersedes global default",
    $"gTot={precedenceG?.ToString("R")??"null"}; type={precedenceType??"null"}; source={precedenceSource??"null"}");
Check(B8110PublicSolarProtectionCatalog.TryResolve("EXTERNAL_BLIND",0.60,1.20,2,"FAST_CLOSED",out var externalBlind,out var externalReason) && Math.Abs(externalBlind.TotalSolarEnergyTransmittance-0.07)<1e-12,
    "external venetian blind resolves source-backed B8110 Table 19 gTot",externalReason??string.Empty);
// Repair6 regression: Reflection Class is an actual B 8110 Table 19/20 selector. Some individual rows
// legitimately contain equal values across classes, so exercise rows where the table distinguishes them.
var blindRc1Ok=B8110PublicSolarProtectionCatalog.TryResolve("EXTERNAL_BLIND",0.60,1.20,1,"HALF_OPEN_45",out var blindRc1,out var blindRc1Reason);
var blindRc4Ok=B8110PublicSolarProtectionCatalog.TryResolve("EXTERNAL_BLIND",0.60,1.20,4,"HALF_OPEN_45",out var blindRc4,out var blindRc4Reason);
Check(blindRc1Ok && blindRc4Ok && Math.Abs(blindRc1.TotalSolarEnergyTransmittance-blindRc4.TotalSolarEnergyTransmittance)>1e-12,
    "Reflection Class changes external-blind Table 19 gTot when the source table distinguishes the class",
    $"RC1={(blindRc1Ok?blindRc1.TotalSolarEnergyTransmittance.ToString("R"):blindRc1Reason)}; RC4={(blindRc4Ok?blindRc4.TotalSolarEnergyTransmittance.ToString("R"):blindRc4Reason)}");
var shutterRc1Ok=B8110PublicSolarProtectionCatalog.TryResolve("EXTERNAL_SHUTTER",0.60,1.20,1,"CLOSED",out var shutterRc1,out var shutterRc1Reason);
var shutterRc4Ok=B8110PublicSolarProtectionCatalog.TryResolve("EXTERNAL_SHUTTER",0.60,1.20,4,"CLOSED",out var shutterRc4,out var shutterRc4Reason);
Check(shutterRc1Ok && shutterRc4Ok && Math.Abs(shutterRc1.TotalSolarEnergyTransmittance-shutterRc4.TotalSolarEnergyTransmittance)>1e-12,
    "Reflection Class changes external-shutter Table 19 gTot",
    $"RC1={(shutterRc1Ok?shutterRc1.TotalSolarEnergyTransmittance.ToString("R"):shutterRc1Reason)}; RC4={(shutterRc4Ok?shutterRc4.TotalSolarEnergyTransmittance.ToString("R"):shutterRc4Reason)}");
// Hotfix9 regression: the ordinary preset owns its active configuration. A stale legacy state from a previously selected
// device family must be ignored instead of poisoning EXTERNAL_BLIND table resolution.
var externalSolarDa=new GH_TestDataAccess().WithInput(0,"EXTERNAL_BLIND").WithInput(1,"AUTOMATIC").WithInput(3,2).WithInput(4,"LOWER_25_UNSHADED");
solar.TestSolve(externalSolarDa);
Check(externalSolarDa.Data.TryGetValue(0,out var externalSolarRaw)&&externalSolarRaw is EawSolarProtection externalSolar&&externalSolar.Data?.Control=="AUTOMATIC"&&externalSolar.Data.ReflectionClass==2&&externalSolar.Data.ClosureState=="FAST_CLOSED",
    "Solar Protection preset owns external active configuration and ignores stale legacy state");
string? externalAutoReason=null;
var externalAutoOk=externalSolarRaw is EawSolarProtection externalBlindPreset && SolarProtectionRuntime.TryResolve(externalBlindPreset.Data!,win.Data!,out var externalAutoResolved,out externalAutoReason);
Check(externalAutoOk,"external blind resolves without public State input",externalAutoReason??string.Empty);
var declaredOverrideDa=new GH_TestDataAccess().WithInput(0,"BETWEEN_GLAZING").WithInput(12,0.22);
new SolarProtectionOverrideComponent().TestSolve(declaredOverrideDa);
Check(declaredOverrideDa.Data.TryGetValue(0,out var declaredOverrideRaw)&&declaredOverrideRaw is EawSolarProtectionOverrideDefinition declaredOverride&&!declaredOverride.HasCompleteOpticalState&&Math.Abs((declaredOverride.DeclaredGTot??0)-0.22)<1e-12,
    "Solar Protection Override accepts thermal-only declared gTot without fake optical coefficients");
var tripleOptics=new EawGlazingOpticalOverrideDefinition(.60,.65,.55,.55,.15,.15,.65,.65,.15,.15,"TEST_GLAZING_OPTICS");
var tripleWithOptics=WindowConstructionFactory.Create("Triple optics","CUSTOM","PVC_3_CHAMBER","THERMALLY_IMPROVED",null,null,0.08,tripleOptics,"TRIPLE","LE_010",12,"ARGON",null,null,null,out var tripleWithOpticsDiag);
Check(tripleWithOptics.Data?.EpbSolarOpticalProperties is not null && !tripleWithOpticsDiag.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase)),
    "CUSTOM triple accepts complete declared glazing optical data for between-glazing gTot regression",string.Join(" | ",tripleWithOpticsDiag.Select(x=>x.Message)));
if(tripleWithOptics.Data?.EpbSolarOpticalProperties is not null)
{
    var betweenData=new EawSolarProtectionData("AUTOMATIC","BETWEEN_GLAZING","","",null,ShadingControlMode.NormativeAutomatic)
    { EpbOpticalState=new EpbSolarProtectionOpticalState("BETWEEN",EpbSolarProtectionPosition.BetweenGlazing,new EpbBidirectionalOpticalProperties(.10,.10,.50,.50),new EpbBidirectionalOpticalProperties(.10,.10,.50,.50),.05,.10,.10,new EpbSourceReference("TEST",null,EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture)),ResolvedPosition=EpbSolarProtectionPosition.BetweenGlazing };
    Check(SolarProtectionRuntime.TryResolve(betweenData,tripleWithOptics.Data,out var betweenResolved,out var betweenReason)&&betweenResolved.TotalSolarEnergyTransmittance is >=0 and <=1,
        "between-glazing thermal gTot resolves through EN ISO 52022-1 when complete optical data are available",betweenReason??string.Empty);
}
var dyn=new DynamicConstructionComponent();
Check(!dyn.Params.Input.Any(p=>p.Name.Equals("Method",StringComparison.OrdinalIgnoreCase)||p.Name.Contains("dTi",StringComparison.OrdinalIgnoreCase)||p.Name.Contains("dTe",StringComparison.OrdinalIgnoreCase)),"Dynamic Construction public route is full-matrix only");

Check(new WeatherDataComponent().Exposure==GH_Exposure.hidden,"Weather Data legacy hidden");
Check(new ExternalClimateComponent().Exposure==GH_Exposure.hidden,"External Climate legacy hidden");
Check(new OccupancyProfileComponent().Exposure==GH_Exposure.hidden,"Occupancy Profile legacy hidden");
Check(new UseContextComponent().Exposure==GH_Exposure.hidden,"Use Context legacy hidden");
Check(new EawGeometryZoneComponent().Exposure==GH_Exposure.hidden,"legacy Zone hidden");
Check(new EawGeometryOpaqueConstructionComponent().Exposure==GH_Exposure.hidden,"legacy Opaque Construction hidden");
Check(new EawGeometryWindowConstructionComponent().Exposure==GH_Exposure.hidden,"legacy Window Construction hidden");
Check(new EawGeometryFixedShadingComponent().Exposure==GH_Exposure.hidden,"legacy Fixed Shading hidden");
Check(new EawGeometrySolarProtectionComponent().Exposure==GH_Exposure.hidden,"legacy Solar Protection hidden");
Check(new EawGeometryThermalBridgeComponent().Exposure==GH_Exposure.hidden,"legacy geometry Thermal Bridge hidden");
Check(new ThermalBridgeModelComponent().Exposure==GH_Exposure.hidden,"legacy Thermal Bridge Model hidden");
Check(new EawProfileZoneUseComponent().Exposure==GH_Exposure.hidden,"legacy Zone Use hidden");
Check(new EawProfileLightingComponent().Exposure==GH_Exposure.hidden,"legacy Lighting hidden");
Check(new ConstructionAssignmentComponent().Exposure==GH_Exposure.hidden,"legacy Construction Assignment hidden");

Console.WriteLine($"Stage B checks: {checks-fail.Count}/{checks} PASS");
if(fail.Count>0){foreach(var f in fail)Console.Error.WriteLine(f);Environment.Exit(1);} 
