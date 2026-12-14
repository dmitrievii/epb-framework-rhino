using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

var fail=new List<string>();
void Check(bool ok,string name,string detail=""){Console.WriteLine($"{(ok?"PASS":"FAIL")} | {name}{(detail.Length>0?" | "+detail:"")}"); if(!ok) fail.Add(name);}
var s=new EpbSourceReference("P722-CONSTR","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
EpbMaterialLayer L(string id,double d,double lambda,double rho,double c,bool dyn=true)=>new(id,id,d,new(lambda,null,s),s){DynamicProperty=dyn?new(rho,c,s):null};
EpbOpaqueConstruction C(string id,params EpbMaterialLayer[] ls)=>new(id,id,ls,s);
var insulation=L("ins",.20,.04,30,1400); var concrete=L("con",.20,1.7,2400,900);
var ci=EawConstructionAuthoringProperties.ResolveMassDistribution(C("I",insulation,concrete),"AUTO");
var ce=EawConstructionAuthoringProperties.ResolveMassDistribution(C("E",concrete,insulation),"AUTO");
var cie=EawConstructionAuthoringProperties.ResolveMassDistribution(C("IE",concrete,insulation,concrete),"AUTO");
var cd=EawConstructionAuthoringProperties.ResolveMassDistribution(C("D",L("c1",.10,1.7,2400,900),L("c2",.10,1.7,2400,900)),"AUTO");
Check(ci.ResolvedClass==Iso52016MassDistributionClass.I,"AUTO external insulation -> I",ci.Reason);
Check(ce.ResolvedClass==Iso52016MassDistributionClass.E,"AUTO internal insulation -> E",ce.Reason);
Check(cie.ResolvedClass==Iso52016MassDistributionClass.IE,"AUTO sandwich -> IE",cie.Reason);
Check(cd.ResolvedClass==Iso52016MassDistributionClass.D,"AUTO distributed -> D",cd.Reason);
Check(ci.Source==EawConstructionAuthoringProperties.AutoSource,"AUTO provenance");
Check(EawConstructionAuthoringProperties.ResolveMassDistribution(C("M",insulation,concrete),"M").ResolvedClass==Iso52016MassDistributionClass.M,"manual M preserved");
try { EawConstructionAuthoringProperties.ResolveMassDistribution(C("missing",new EpbMaterialLayer("x","x",.2,new(.04,null,s),s)),"AUTO"); Check(false,"AUTO missing rho/c fails"); } catch(InvalidOperationException){ Check(true,"AUTO missing rho/c fails"); }
var light=EawConstructionAuthoringProperties.ResolveSurfaceColour("LIGHT"); var mid=EawConstructionAuthoringProperties.ResolveSurfaceColour(null); var dark=EawConstructionAuthoringProperties.ResolveSurfaceColour("DARK");
Check(light.Colour==EawSurfaceColourClass.Light && Math.Abs(light.SolarAbsorptance-.3)<1e-12,"light alpha_sol=.3");
Check(mid.Colour==EawSurfaceColourClass.Intermediate && Math.Abs(mid.SolarAbsorptance-.6)<1e-12,"default intermediate alpha_sol=.6");
Check(dark.Colour==EawSurfaceColourClass.Dark && Math.Abs(dark.SolarAbsorptance-.9)<1e-12,"dark alpha_sol=.9");
var root=Directory.GetCurrentDirectory();
var contract=File.ReadAllText(Path.Combine(root,"specification/phase4/grasshopper_component_contract_v1.json"));
Check(contract.Contains("\"Mass Distribution\"") && contract.Contains("\"Surface Colour\""),"construction public inputs present");
var assignment=File.ReadAllText(Path.Combine(root,"src/IVANCALC.Eaw.Grasshopper/Components/Building/ClimateAndBuildingContextComponents.cs"));
var marker=assignment.IndexOf("public sealed class ConstructionAssignmentComponent",StringComparison.Ordinal); var tail=assignment.Substring(marker,Math.Min(18000,assignment.Length-marker));
Check(!tail.Contains("Wall Mass Distribution",StringComparison.Ordinal) && !tail.Contains("Roof Surface Colour",StringComparison.Ordinal),"assignment no physical-property owner");
var opaqueRuntime=File.ReadAllText(Path.Combine(root,"src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Envelope/ConstructionComponentRuntime.cs"));
Check(opaqueRuntime.Contains("construction.Data.SurfaceColourClass") && opaqueRuntime.Contains("construction.Data.SolarAbsorptanceSource"),"opaque surface consumes construction colour");



// Alpha38: heat-capacity ownership is deliberately split into three non-interchangeable quantities.
var capacityStack=C("CAP",insulation,concrete);
var kStatic=ConstructionAssignmentMaterializer.StaticArealHeatCapacity(capacityStack);
var kStaticExpected=.20*30*1400 + .20*2400*900;
Check(Math.Abs(kStatic-kStaticExpected)<1e-9,"kappa_static is exact sum rho*c*d",$"actual={kStatic:0.###}; expected={kStaticExpected:0.###}");
var kInt=ConstructionAssignmentMaterializer.InteriorEffectiveArealHeatCapacity(capacityStack,EawConstructionRole.ExternalWall);
Check(kInt>0 && double.IsFinite(kInt),"kappa_int_eff positive ISO13786 interior-side value",$"kInt={kInt:0.###}");
Check(Math.Abs(kInt-kStatic)>1e-3,"kappa_int_eff is not silently aliased to kappa_static",$"kInt={kInt:0.###}; kStatic={kStatic:0.###}");

EpbConstructionThermalPerformance Perf(double u)
{
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0,u);
    return new EpbConstructionThermalPerformance("FIX",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,s,Array.Empty<string>());
}
var capModel=new BuildingModelSnapshot
{
    ModelId="P722_CAPACITY",IsValid=true,
    Zones=new[]{new ZoneRecord{ZoneId="ZC",BuildingId="B",StoreyId="S",GeometryRevision="ZC",VolumeM3=100,FloorAreaM2=40}},
    Boundaries=new[]{new BoundaryRecord{BoundaryId="BC",BuildingId="B",StoreyId="S",ZoneId="ZC",GeometryRevision="BCG",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=10,NetOpaqueAreaM2=10,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}}
};
var capAssigned=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"CAP",capacityStack,Perf(.4),Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,.6,"Outdoors",s,ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin:kStatic,HeatCapacitySource:"TEST_KMOP");
var capAssignment=ConstructionAssignmentMaterializer.Create(capModel,new[]{capAssigned});
var capResolved=capAssignment.OpaqueConstructions[EawConstructionRole.ExternalWall];
Check(Math.Abs(capResolved.StaticArealHeatCapacityJoulesPerSquareMetreKelvin!.Value-kStatic)<1e-9,"assigned construction preserves kappa_static");
Check(Math.Abs(capResolved.Iso52016ArealHeatCapacityJoulesPerSquareMetreKelvin!.Value-kStatic)<1e-9,"assigned construction preserves independent kappa_mop");
Check(Math.Abs(capResolved.InteriorEffectiveArealHeatCapacityJoulesPerSquareMetreKelvin!.Value-kInt)<1e-9,"assigned construction resolves kappa_int_eff separately");
var capByZone=EawResolvedEpbModelMaterializer.ResolveZoneThermalCapacity(capModel,capAssignment,out var capDiag);
var zcap=capByZone["ZC"];
Check(!capDiag.Any(x=>x.StartsWith("ERROR:",StringComparison.Ordinal)),"zone effective capacity resolves without error",string.Join(";",capDiag));
Check(Math.Abs(zcap.OpaqueEffectiveHeatCapacityJoulesPerKelvin-kInt*10)<1e-6,"Austrian monthly C_zone uses sum kappa_int_eff*A",$"actual={zcap.OpaqueEffectiveHeatCapacityJoulesPerKelvin:0.###}; expected={kInt*10:0.###}");
Check(Math.Abs(zcap.StaticOpaqueHeatCapacityJoulesPerKelvin-kStatic*10)<1e-6,"static aggregate remains audit-only distinct value");
Check(Math.Abs(zcap.VolumetricHeatCapacityWattHoursPerCubicMetreKelvin-(kInt*10/100/3600))<1e-9,"reported C/V/3600 has Wh/(m3K) units");

// Stage C: one physical thermal bridge must be allocated exactly once across multiple zones.
var bridgeModel=new BuildingModelSnapshot
{
    ModelId="P722_TB_ALLOC",
    IsValid=true,
    Zones=new[]
    {
        new ZoneRecord{ZoneId="ZA",BuildingId="B",StoreyId="S",GeometryRevision="ZA",VolumeM3=100,FloorAreaM2=40},
        new ZoneRecord{ZoneId="ZB",BuildingId="B",StoreyId="S",GeometryRevision="ZB",VolumeM3=100,FloorAreaM2=40},
    }
};
var bridgePerf=new EpbLinearThermalBridgePerformance(
    "TB_AB",EpbThermalBridgeTopology.Other,null,10.0,0.10,EpbDimensionSystem.External,
    EpbThermalBridgeMethodKind.ExplicitProjectValue,s,Array.Empty<string>());
var bridgeNoAllocation=new EawAssignedLinearThermalBridge(bridgePerf,ZoneIds:new[]{"ZA","ZB"});
var unresolvedBridge=ConstructionAssignmentMaterializer.Create(bridgeModel,Array.Empty<EawAssignedOpaqueConstruction>(),linearBridges:new[]{bridgeNoAllocation});
Check(unresolvedBridge.Diagnostics.Any(x=>x.StartsWith("ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_REQUIRED:TB_AB",StringComparison.Ordinal)),"multi-zone bridge without allocation fails closed");

var bridgeAllocated=new EawAssignedLinearThermalBridge(
    bridgePerf,ZoneIds:new[]{"ZA","ZB"},ZoneAllocations:new[]{
        new EawThermalBridgeZoneAllocation("ZA",0.40),
        new EawThermalBridgeZoneAllocation("ZB",0.60),
    });
var resolvedBridge=ConstructionAssignmentMaterializer.Create(bridgeModel,Array.Empty<EawAssignedOpaqueConstruction>(),linearBridges:new[]{bridgeAllocated});
Check(!resolvedBridge.Diagnostics.Any(x=>x.StartsWith("ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_",StringComparison.Ordinal)),"explicit multi-zone bridge allocation accepted");
Check(Math.Abs(bridgeAllocated.ResolvedZoneAllocations.Sum(x=>x.ConductanceWattsPerKelvin)-bridgePerf.ConductanceWattsPerKelvin)<1e-12,"multi-zone bridge allocation preserves global W/K");

var bridgeMismatch=new EawAssignedLinearThermalBridge(
    bridgePerf,ZoneIds:new[]{"ZA","ZB"},ZoneAllocations:new[]{
        new EawThermalBridgeZoneAllocation("ZA",0.40),
        new EawThermalBridgeZoneAllocation("ZB",0.50),
    });
var mismatchBridge=ConstructionAssignmentMaterializer.Create(bridgeModel,Array.Empty<EawAssignedOpaqueConstruction>(),linearBridges:new[]{bridgeMismatch});
Check(mismatchBridge.Diagnostics.Any(x=>x.StartsWith("ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_SUM_MISMATCH:TB_AB",StringComparison.Ordinal)),"bridge allocation sum mismatch fails closed");
if(fail.Count>0){Console.Error.WriteLine("PHASE 7.22 CONSTRUCTION OWNERSHIP FAILED: "+string.Join(", ",fail));return 1;} Console.WriteLine("PHASE 7.22 CONSTRUCTION OWNERSHIP PASS: 25 checks"); return 0;
