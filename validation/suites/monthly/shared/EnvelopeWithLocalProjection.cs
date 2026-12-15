using System.Reflection;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Serialization;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Orchestration;
public static class EnvelopeIntegration {
 public static (BuildingModelSnapshot bld,EawConstructionAssignment construction,EnvelopeDeclarations decl) Build(EawProject p,string? declaredSurfaceColour=null){var z=p.UseZones.Single();var zid=z.Id.Value;var name=p.Building.Name;
var bld=new BuildingModelSnapshot{ModelId=name,IsValid=true,Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=z.ConditionedGrossVolumeCubicMetres,ZoneIds=new[]{zid}}},Storeys=Enumerable.Range(0,p.Building.NumberOfConditionedStoreys).Select(i=>new StoreyRecord{StoreyId=$"S{i}",BuildingId="B",LevelIndex=i,ZoneIds=i==0?new[]{zid}:Array.Empty<string>()}).ToArray(),Zones=new[]{new ZoneRecord{ZoneId=zid,BuildingId="B",StoreyId="S0",GeometryRevision="ZG",ExternalKey=z.Name,VolumeM3=z.ConditionedGrossVolumeCubicMetres,FloorAreaM2=z.ConditionedGrossFloorAreaSquareMetres}}};
var decl=new EnvelopeDeclarations(name,new(),new());decl.MassClasses.Add(zid,new("ZG",z.ConstructionMassClass,"Original source mass class"));
var bs=new List<BoundaryRecord>();var os=new List<OpeningRecord>();var ovs=new List<EawOpaqueEnvelopeOverride>();var wvs=new List<EawWindowEnvelopeOverride>();
var src=new EpbSourceReference("Original validation U/g values", "1", EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
foreach(var e in p.OpaqueElements){var id=e.Id.Value;var cond=e.BoundaryType==BoundaryType.UnconditionedSpace?BoundaryConditionKind.InteriorUnmodelledSpace:e.BoundaryType==BoundaryType.Ground?BoundaryConditionKind.Ground:BoundaryConditionKind.Outdoors;var role=e.TiltDegrees>45?BoundaryRole.Wall:id=="BOTTOM"?BoundaryRole.Floor:cond==BoundaryConditionKind.Outdoors?BoundaryRole.Roof:BoundaryRole.Ceiling;
var b=new BoundaryRecord{BoundaryId=id,BuildingId="B",StoreyId="S0",ZoneId=zid,GeometryRevision="BG",Role=role,Condition=cond,ThermalTreatment=cond==BoundaryConditionKind.InteriorUnmodelledSpace?ThermalBoundaryTreatment.Adiabatic:ThermalBoundaryTreatment.External,GrossAreaM2=e.AreaSquareMetres,NetOpaqueAreaM2=e.AreaSquareMetres,TiltDegrees=e.TiltDegrees,AzimuthDegrees=e.AzimuthDegrees};bs.Add(b);
if(cond==BoundaryConditionKind.InteriorUnmodelledSpace)decl.Boundaries.Add(id,new("BG",e.TemperatureCorrectionFactorHeating,e.TemperatureCorrectionFactorCooling,"Original source factors"));
var u=e.ThermalTransmittanceWattsPerSquareMetreKelvin;var perf=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,.13,.04,1/u-.17,1/u,u,0,u);var cp=new EpbConstructionThermalPerformance("Declared U",perf with{HeatFlowDirection=EpbHeatFlowDirection.Upward},perf,perf with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.ProjectOverride,src,Array.Empty<string>());
var colour=declaredSurfaceColour is null ? (EawSurfaceColourClass.Intermediate,e.SolarAbsorptance,"Historical fixture") : EawConstructionAuthoringProperties.ResolveSurfaceColour(declaredSurfaceColour);
var a=new EawAssignedOpaqueConstruction(EawResolvedEpbModelMaterializer.ResolveRole(b),id,null,cp,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,colour.Item1,colour.Item2,cond.ToString(),src);ovs.Add(new(id,a));}
foreach(var e in p.TransparentElements){var id=e.Id.Value;var host=bs.Single(b=>b.Role==BoundaryRole.Wall&&b.AzimuthDegrees==e.AzimuthDegrees);host.GrossAreaM2+=e.GrossAreaSquareMetres;host.OpeningAreaM2+=e.GrossAreaSquareMetres;host.OpeningIds=host.OpeningIds.Append(id).ToArray();os.Add(new OpeningRecord{OpeningId=id,HostBoundaryId=host.BoundaryId,ZoneId=zid,BuildingId="B",StoreyId="S0",GeometryRevision="WG",AreaM2=e.GrossAreaSquareMetres,AzimuthDegrees=e.AzimuthDegrees,TiltDegrees=e.TiltDegrees});var perf=new EpbFenestrationThermalPerformance("Declared U",EpbFenestrationProductKind.Window,e.ThermalTransmittanceWattsPerSquareMetreKelvin,null,null,null,null,null,null,EpbThermalTransmittanceSourceKind.ProjectOverride,src,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());var a=new EawAssignedWindowConstruction(EawConstructionRole.Window,id,perf,e.SolarEnergyTransmittance,null,e.EffectiveGlazingFraction,"Outdoors",src);wvs.Add(new(id,a,e.Shading.FixedShadingFactorHeating,e.Shading.FixedShadingFactorCooling,e.Shading.TotalSolarEnergyTransmittanceActivated,e.Shading.ControlMode.ToString()));}
bld.Boundaries=bs;bld.Openings=os;bld.Zones[0].BoundaryIds=bs.Select(x=>x.BoundaryId).ToArray();bld.Zones[0].OpeningIds=os.Select(x=>x.OpeningId).ToArray();
var construction=new EawConstructionAssignment(bld,new Dictionary<EawConstructionRole,EawAssignedOpaqueConstruction>(),null,Array.Empty<EawAssignedLinearThermalBridge>(),Array.Empty<EawAssignedPointThermalBridge>(),null,Array.Empty<EawConstructionAuditRow>(),Array.Empty<EawIso52016NodeAuditRow>(),Array.Empty<string>(),ovs.ToDictionary(x=>x.BoundaryId),wvs.ToDictionary(x=>x.OpeningId));
return (bld,construction,decl);}
 public static EawModel Resolve(EawProject p,BuildingModelSnapshot bld,EawConstructionAssignment construction,EnvelopeDeclarations decl,EawZoneAssignmentPlan plan,GH_TestDataAccess? climateDa=null){
 void Edit(object obj,string n,params object?[] v)=>obj.GetType().GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(obj,v);
 if(climateDa==null){var cadastral=p.Location.CadastralCommunityNumber??new At2025ClimateDataRepository().FindLocationsByName(p.Location.Municipality).Single(x=>p.Location.ElevationMetres>=x.ElevationMinimumMetres&&p.Location.ElevationMetres<=x.ElevationMaximumMetres).CadastralCommunityNumber;
 climateDa=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,cadastral).WithInput(3,p.Location.ElevationMetres);new ClimateComponent().TestSolve(climateDa);}
 var comp=new EpbModelComponent();Edit(comp,"SetAtEnvelope",decl,bld);if(plan.InstalledPhysicalSelection is null && plan.InstalledT59ApSelection is null && plan.InstalledCatalogInputs is null && plan.HebStudy is null && plan.SharedMonthlyPlan is null && plan.IndependentMonthlyPlantGroups is null)Edit(comp,"SetNationalAssessment",p.RegulatoryContext.AssessmentType);var chunk=new GH_Chunk();Edit(comp,"WriteAtEnvelope",chunk);Edit(comp,"WriteNationalAssessment",chunk);comp=new EpbModelComponent();Edit(comp,"ReadAtEnvelope",chunk);Edit(comp,"ReadNationalAssessment",chunk);
 var da=new GH_TestDataAccess().WithInput(0,climateDa.Data[0]!).WithInput(1,bld).WithInput(2,construction).WithInput(3,plan);comp.TestSolve(da);var m=(da.Data.GetValueOrDefault(0) as EawModelGoo)?.Value??throw new Exception("No EPB Model");if(!m.IsAuthoringReady)throw new Exception("Model not ready: "+string.Join(";",m.AuthoringDiagnostics.Select(d=>d.Message)));return m;}
 public static void AuthorVentilation(ZoneManagerComponent manager,EawProject p,IReadOnlyList<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>? declaredFans=null){
 void Edit(string n,params object?[] v)=>manager.GetType().GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,v);
 var v=p.VentilationDefinitions.Single();var n50=p.AirTightnessDefinitions.Single().AirChangeRateAt50PascalPerHour;
 Edit("SetBuildingN50",n50);Edit("SetSystemService","Ventilation",v.Mode==VentilationMode.Natural?"NATURAL":v.HeatRecoveryTemperatureEfficiency.HasValue?"MECHANICAL_AIR_RENEWAL":"MECHANICAL_AIR_RENEWAL_NO_HR");
 Edit("SetNightVentilationAvailable",v.NightVentilationAvailable);
 if(v.Mode!=VentilationMode.Natural){Edit("SetVentilationAirflow","CUSTOM",v.MechanicalAirFlowCubicMetresPerHour,v.MechanicalVentilatedVolumeFraction);Edit("SetVentilationHeatRecovery",v.HeatRecoveryMoistureEfficiency.HasValue?"HEAT_AND_MOISTURE":v.HeatRecoveryTemperatureEfficiency.HasValue?"SENSIBLE":"NONE",v.HeatRecoveryTemperatureEfficiency,v.HeatRecoveryMoistureEfficiency);Edit("SetVentilationAdvanced",v.SummerBypassAvailable,v.GroundHeatExchangerEfficiencyHeating,v.GroundHeatExchangerEfficiencyCooling);Edit("SetVentilationDuctCorrection",(double?)v.HeatRecoveryDuctCorrectionFactor);}
 if(declaredFans is {Count:1} && declaredFans[0].ResidentialMechanicalNightVentilation==false && declaredFans[0].UseNormativeDefaultSfp && declaredFans[0].DailyRltHoursOverride==24){var mode=declaredFans[0].SfpUsageClass switch {IVANCALC.Eaw.Normative.At2025.H5057_1.H5057SfpUsageClass.CentralMultiFamily=>ResidentialFanBinding.Central,IVANCALC.Eaw.Normative.At2025.H5057_1.H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily=>ResidentialFanBinding.Decentralized,_=>throw new Exception("Unexpected residential fan source")};Edit("SetVentilationFans",mode,null,null,null,null,null,null);}
 if(p.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding){Edit("SetLightingMethod","Benchmark");Edit("SetLightingParameter","Luminaire","RasterPrismatic");Edit("SetLightingParameter","Lamp","LedUnspecified");Edit("SetLightingParameter","Occupancy","ManualOnOff");Edit("SetLightingParameter","Constant","NonDimmable");}
 }
 public static void AuthorLighting(ZoneManagerComponent manager,IReadOnlyList<EawLightingSystemDefinition> lighting){
 if(lighting.Count==0)return;
 var e=lighting.Single();var d=e.H5059;
 if(d.AreaFraction!=1||e.B8110RoomLoadFactor!=1||d.DetailedEvidence is not null||e.DaylightDeskModel is not null||e.DimmingCurve is not null||e.SwitchingGroups is not null)throw new Exception("Lighting recipe requires a single standard-room-load segment without detailed inputs.");
 void Edit(string n,params object?[] v)=>manager.GetType().GetMethod(n,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,v);
 Edit("SetLightingMethod",d.Method.ToString());Edit("SetLightingParameter","Luminaire",d.LuminaireType.ToString());Edit("SetLightingParameter","Lamp",d.LampType.ToString());Edit("SetLightingParameter","Occupancy",d.OccupancyControl.ToString());Edit("SetLightingParameter","Constant",d.ConstantLightSystem.ToString());Edit("SetLightingEmergency",d.EmergencyLighting);Edit("SetLightingPower",d.SpecificConnectedLightingPowerWattsPerSquareMetre);
 }
 public static EawProject WithResolvedEnvelope(EawProject p,EawModel m){var q=m.CoreProject??throw new Exception("No core project");return p with {OpaqueElements=q.OpaqueElements,TransparentElements=q.TransparentElements,UseZones=p.UseZones.Select(x=>x with{ConstructionMassClass=q.UseZones.Single(y=>y.Id==x.Id).ConstructionMassClass,EffectiveHeatCapacityKiloJoulesPerKelvin=q.UseZones.Single(y=>y.Id==x.Id).EffectiveHeatCapacityKiloJoulesPerKelvin}).ToArray()};}
 public static void AuditInputs(string id,EawModel direct,EawModel contextual,string output){
 var opt=new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals,Converters={new JsonStringEnumConverter()}};
 object Data(EawModel m)=>new {Project=m.CoreProject, m.HeatingDhwDefinitions,m.RltDefinitions,m.CoolingDefinitions,m.LightingDefinitions,m.ClimateBasis,m.ThermalBridgeMethod,m.InstalledPhysicalSelection,m.InstalledCatalogInputs, m.OpaqueSolarInputs};
 Directory.CreateDirectory(Path.Combine(output,"inputs"));File.WriteAllText(Path.Combine(output,"inputs",id+"-direct.json"),JsonSerializer.Serialize(Data(direct),opt));File.WriteAllText(Path.Combine(output,"inputs",id+"-contextual.json"),JsonSerializer.Serialize(Data(contextual),opt));
 }
 public static void Direct(string id,EawModel m,string output){try {var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(m)).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(da);var data=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;var receipt=data?.SixStateProduction;T59ProjectionCheck.Check(data,id,Path.Combine(output,"T59-direct-projection.json"));ReportCheck.Check(da,id,output);var opt=new JsonSerializerOptions{WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};Directory.CreateDirectory(Path.Combine(output,"direct"));File.WriteAllText(Path.Combine(output,"direct",id+".receipt.json"),JsonSerializer.Serialize(new{Case=id,Receipt=receipt,Status=data?.Status,Diagnostics=data?.Diagnostics},opt));ReportCheck.VerifyPhysical(m,id,output);Console.WriteLine("DIRECT "+id+" states="+receipt?.States.Count+" "+data?.Status);}catch(Exception e){Console.WriteLine("DIRECT HOLD "+id+" "+e.Message);}}
}
