using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Analysis.Contracts;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.En16798;
using IVANCALC.Epb.Core.Building;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Occupancy;
using System.Reflection;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using Roster=IVANCALC.Eaw.Grasshopper.Runtime.AhuSourceRegistry;
using Rlt=IVANCALC.Eaw.Grasshopper.Runtime.AhuOnlyCoolingBinding;
using Settle=IVANCALC.Eaw.Grasshopper.Runtime.AhuEnergySettlement;
using IVANCALC.Epb.Iso52016;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using I=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using E=IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;
using VC=IVANCALC.Eaw.BuildingIntegration.AhuVavControl;
using C=IVANCALC.Eaw.BuildingIntegration.CavCalendar;
using Group=IVANCALC.Eaw.Grasshopper.Runtime.AhuGroup;
using IVANCALC.Eaw.Orchestration;

/// <summary>Reusable ordinary Zone Manager → Climate → EPB Model authoring for M01-F01-R1.
/// A blocked execution attempt throws; never returns a synthetic model or bypasses a gate.</summary>
public static class M01Factory
{
    public const string FrozenGate="HF7HF4HF1-ROSTER-HOLD: active Multi-AHU roster is not yet admitted to ordinary or research Calculate; shared accepted-hour plant settlement must be connected";
    public static EawModelGoo Create(string repositoryRoot,string outputDirectory)=>Build(repositoryRoot,outputDirectory,true);
    public static EawModelGoo CreateGraphProbe(string repositoryRoot,string outputDirectory)=>Build(repositoryRoot,outputDirectory,false);
    private static EawModelGoo Build(string repositoryRoot,string outputDirectory,bool requireLocalDhw)
    {
var root=repositoryRoot; var output=outputDirectory; Directory.CreateDirectory(output);
// Explicit synthetic model provenance, not measured/product or normative source closure.
const string source="MODEL:M01-F01-R2:NEW_SYNTHETIC_PHYSICAL_MODEL";
var opt=new JsonSerializerOptions{WriteIndented=true,Converters={new JsonStringEnumConverter()}};
int checks=0;
void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);checks++;Console.WriteLine("PASS "+label);}
void Save(string name,object value)=>File.WriteAllText(Path.Combine(output,name+".json"),JsonSerializer.Serialize(value,opt));
void Hold(Action a,string label){bool rejected=false;try{a();}catch(InvalidOperationException){rejected=true;}Check(rejected,label);}
var ids=new[]{"Z1","Z2","Z3","Z4"};
var zoneIds=ids.Select(z=>new ZoneId(z)).ToArray();
var byAhu=new Dictionary<string,string[]>{{"AHU-A",new[]{"Z1","Z2"}},{"AHU-B",new[]{"Z3","Z4"}}};
using var profiles=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"src","IVANCALC.Eaw.Normative.At2025","Resources","usage-profiles.json")));
var office=profiles.RootElement.GetProperty("profiles").EnumerateArray().Single(p=>p.GetProperty("id").GetString()=="OFFICE");
var days=office.GetProperty("monthlyUsageDays").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
double dailyHours=office.GetProperty("dailyRltHours").GetDouble(), ach=office.GetProperty("rltAirChangePerHour").GetDouble(), dhwWh=office.GetProperty("dailyDhwHeatDemandWhPerSquareMetre").GetDouble();
var area=IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry.B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(50);
var volume=IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry.B8110ReferenceGeometryConventions.VentilationReferenceVolumeFromReferenceFloorArea(area);
var required=volume*ach;
Check(area==40&&volume==104&&required==208&&dailyHours==14&&days.Sum()==269&&dhwWh==9&&office.GetProperty("humidityRequirement").GetString()=="withTolerance","exact OFFICE R1 normative inputs");
void RequireRating(double rated){if(rated<required)throw new InvalidOperationException("M01-R1 fixture flow below OFFICE normative process requirement");}
Hold(()=>RequireRating(200),"original F01 AHU-A 200 m3/h under-rated");
Hold(()=>RequireRating(150),"original F01 AHU-B 150 m3/h under-rated");
RequireRating(250);RequireRating(220);
Check(250>=required&&220>=required,"R1 nameplates sufficient for normative flow");
var normativeMonths=days.Select((count,m)=>(IReadOnlyList<H5057CavOperatingInterval>)Enumerable.Range(0,count).Select(d=>new H5057CavOperatingInterval(d*24,d*24+dailyHours)).ToArray()).ToArray();
H5057CommonCavCalendar NormativeCalendar(string owner,string[] zones)
{
    // Declared coincident monthly-equivalent placement: start=0, not physical clock/date authority.
    // Coordinated with V in issue #4; same interval construction as H5057SynchronizedNormativeCav.
    var calendar=new H5057CommonCavCalendar(source+":OFFICE:COINCIDENT_MONTH_EQUIVALENT_START_0:"+owner,zones.Select(z=>new H5057CavBranchCalendar(z,normativeMonths)).ToArray());
    calendar.ValidateStructure(zones);
    double total=0;
    for(int m=0;m<12;m++)total+=calendar.ResolveMonth(m,DateTime.DaysInMonth(2001,m+1),zones.ToDictionary(z=>z,z=>days[m]*dailyHours,StringComparer.Ordinal));
    Check(total==3766&&total*required*zones.Length==1566656,"independent OFFICE synchronized calendar "+owner);
    return calendar;
}
Save("M01-R1-profile",new{Profile=office,ReferenceAreaM2=area,ReferenceVolumeM3=volume,NormativeBranchM3H=required,PhysicalBranchM3H=new[]{250,220},NormativeMonthlyHours=days.Select(d=>d*dailyHours),NormativeHours=days.Sum()*dailyHours,DhwWhPerM2Day=dhwWh,CalendarPlacement="DECLARED_MONTH_EQUIVALENT_START_0; not actual dates or dHeiz"});
var raw=JsonSerializer.Deserialize<J.FrozenNetwork>(File.ReadAllText(Path.Combine(root,"validation","stage_j_two_zone_frozen_network.json")),opt)!;
var networks=byAhu.Select(kv=>raw with{AhuId=kv.Key,Nodes=raw.Nodes.Select(n=>n.ZoneId=="Z1"?n with{ZoneId=kv.Value[0]}:n.ZoneId=="Z2"?n with{ZoneId=kv.Value[1]}:n).ToArray(),Ducts=raw.Ducts.Select(d=>d.Id=="REC"?d with{DesignOpening=0}:d.Id=="VAV2"?d with{ResistancePaPerM3sSquared=6000}:d).ToArray()}).ToArray();
IReadOnlyList<IReadOnlyList<H5057CavOperatingInterval>> Months(int start,int end)=>Enumerable.Range(1,12).Select(m=>(IReadOnlyList<H5057CavOperatingInterval>)Enumerable.Range(0,DateTime.DaysInMonth(2001,m)).Select(d=>new H5057CavOperatingInterval(d*24+start,d*24+end)).ToArray()).ToArray();
V.Input Exterior(string zone)=>new(zone,"SITE",0,1.2,293.15,278.15,293.15,1.2,1.2,4,new[]{new V.PressurePath(zone+":L1",V.PathCategory.Leakage,1,.6,100,.65,source),new V.PressurePath(zone+":L2",V.PathCategory.Leakage,2,-.4,100,.65,source)},Array.Empty<V.WindowPath>(),Array.Empty<V.MechanicalPath>(),-2000,2000,1e-5,1e-12,120);
var air=byAhu.Select(kv=>new ProfileBoundaries.AirUnit(kv.Key,1,420,101325,1.2,.5,0,20,0,0,false,true,
    kv.Value.Select(z=>new ProfileBoundaries.AirZone(z,kv.Key=="AHU-A"?250:220,.004,Exterior(z),1,source)).ToArray(),source)
    {CommonCavCalendar=new H5057CommonCavCalendar(source+":PHYSICAL:"+kv.Key,kv.Value.Select(z=>new H5057CavBranchCalendar(z,Months(kv.Key=="AHU-A"?6:8,kv.Key=="AHU-A"?14:16))).ToArray()),NormativeCavCalendar=NormativeCalendar(kv.Key,kv.Value)}).ToArray();
var coldKind=H5058CoolingSystemKind.WaterCooledCentralCompression;
var machine=new H5058GeneratorMachineDefinition("M01-DECLARED-COLD",20,coldKind);
var declaredCold=new EawCoolingSystemData(zoneIds,"None",null,null,new(coldKind,H5050EnergyCarrier.Electricity,20,null,null,machine,false,source),null,new(zoneIds,coldKind,source,CoolingTopology:H5058CoolingTopology.RltOnly,NominalCoolingCapacityKilowatts:20),false,source){RltOnlyCompressorEer=3};
EawRltSystemData AirRow(ProfileBoundaries.AirUnit a)=>new(a.Zones.Select(z=>new ZoneId(z.ZoneId)).ToArray(),"M01",H5057SystemKind.ConstantVolumeProcess,H5057ConditioningKind.HeatingHumidificationCooling,a.Zones.Sum(z=>z.MinimumSupplyM3H),H5057HeatRecoveryKind.Heat,.5,0,null,null,null,null,null,true,null,false,source){PhysicalAhuOwnerId=a.AhuId};
var rows=air.Select(AirRow).ToArray();
Check(Rlt.MatchesAirOwners(declaredCold,rows,true),"M01 exact shared chiller service coverage");
Check(Rlt.MatchesAirOwners(declaredCold,rows.Reverse(),true),"owner order independent");
Check(!Rlt.MatchesAirOwners(declaredCold,new[]{rows[0]},true),"missing owner rejected");
Check(!Rlt.MatchesAirOwners(declaredCold,new[]{rows[0],rows[1] with{PhysicalAhuOwnerId=rows[0].PhysicalAhuOwnerId}},true),"duplicate AHU identity rejected");
Check(!Rlt.MatchesAirOwners(declaredCold,new[]{rows[0],rows[1] with{PhysicalAhuOwnerId=null}},true),"missing physical owner identity rejected");
Check(!Rlt.MatchesAirOwners(declaredCold,new[]{rows[0],rows[1] with{ZoneIds=new[]{zoneIds[0],zoneIds[3]}}},true),"duplicate and missing zone rejected");
Check(!Rlt.MatchesAirOwners(declaredCold,new[]{rows[0],rows[1] with{ZoneIds=rows[1].ZoneIds.Append(new ZoneId("EXTRA")).ToArray()}},true),"foreign zone rejected");
Check(!Rlt.MatchesAirOwners(declaredCold,rows,false),"inconsistent heat recovery rejected");
Check(Rlt.MatchesAirOwners(declaredCold with{ZoneIds=rows[0].ZoneIds},new[]{rows[0]},true),"one independently served plant remains valid");
Check(Rlt.MatchesAirOwners(declaredCold with{ZoneIds=rows[1].ZoneIds},new[]{rows[1]},true),"second independently served plant remains valid");
Save("coverage",new{checks,DeclaredCold=declaredCold,Air=rows});
var building=new BuildingModelSnapshot{ModelId="M01-F01",IsValid=true,Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=600,ZoneIds=ids}},Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=ids}},Zones=ids.Select(z=>new ZoneRecord{ZoneId=z,BuildingId="B",StoreyId="S",GeometryRevision=z,FloorAreaM2=50,VolumeM3=150}).ToArray(),Boundaries=ids.Select(z=>new BoundaryRecord{BoundaryId="EXT-"+z,BuildingId="B",StoreyId="S",ZoneId=z,GeometryRevision="EXT-"+z+"G",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=20,NetOpaqueAreaM2=20,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}).ToArray(),SurfaceElements=ids.Select(z=>new SurfaceElementRecord{SurfaceElementId="SE-EXT-"+z,ParentBoundaryId="EXT-"+z,BuildingId="B",StoreyId="S",ZoneId=z,GeometryRevision="EXT-"+z+"G",SurfaceDomainId="SD-EXT-"+z,Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=180}).ToArray(),Validation=Array.Empty<ValidationMessage>()};

var manager=new ZoneManagerComponent();
object? Edit(ZoneManagerComponent m,string name,params object?[] values)
{
    var method=typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)??throw new InvalidOperationException("Missing ordinary authoring command "+name);
    try{return method.Invoke(m,values);}catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException inner){throw inner;}
}
EawZoneAssignmentPlan Solve(ZoneManagerComponent m,string phase)
{
    var da=new GH_TestDataAccess().WithInput(0,building);m.TestSolve(da);
    var plan=da.Data.GetValueOrDefault(0) as EawZoneAssignmentPlan??throw new InvalidOperationException("No authoring plan at "+phase);
    var diag=(da.Data.GetValueOrDefault(9) as EawDiagnosticsGoo)?.Value.Entries;
    Save(phase,new{plan.Summary,plan.IsPlaceholder,plan.Rows,plan.IndoorConditionsByZoneId,plan.Systems,plan.CanonicalTechnicalSystems,plan.CanonicalH505xNumericalAdapter,Diagnostics=diag});
    Console.WriteLine(phase+": "+plan.Summary+" Placeholder="+plan.IsPlaceholder);
    return plan;
}
_=Solve(manager,"initial");
Edit(manager,"ActivateSet","Default");Edit(manager,"SetProfile","OFFICE");Edit(manager,"SetMode","Systems");Edit(manager,"ActivateSet","Default");
Edit(manager,"SetSystemService","Heating","GAS_STANDARD_BOILER");Edit(manager,"SetSystemService","Cooling","WATER_COOLED_CENTRAL_COMPRESSION");Edit(manager,"SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");Edit(manager,"SetDefaultDhw","NOT_INSTALLED");Edit(manager,"SetPhysicalServiceView","Heating");
_=Solve(manager,"presets");
foreach(var (key,value) in new[]{("HeatingCurveIndoor",20d),("HeatingCurveOutdoorDesign",-12d),("HeatingCurveLimit",24d),("HeatingExternalPipeAmbient",0d),("HeatingDistributionLength",4d),("HeatingRiserLength",1d),("HeatingBranchLength",5d),("HeatingFlowDesign",60d),("HeatingReturnDesign",35d)})Edit(manager,"SetHeatingCircuitNumeric",key,value);
Edit(manager,"SetHeatingPipeLocation","HeatingDistributionLocation","Conditioned");Edit(manager,"SetHeatingPipeLocation","HeatingRiserLocation","Conditioned");Edit(manager,"SetHeatingFittingsInsulated","True");
Edit(manager,"SetHeatingNumeric","HeatingGeneratorMaxAvailable",20d);Edit(manager,"SetHeatingNumeric","HeatingGeneratorEfficiency",.9d);
var basePlan=Solve(manager,"heat");Check(!basePlan.IsPlaceholder,"ordinary M01 heating base");
var hId=basePlan.Systems!.Heating.SelectMany(h=>h.Data!.ResolvedGenerationPlant!.Generators).Single().Id;
var draft=(NormativeVentilationDraft)Edit(manager,"BuildingAhuDraft")!;
draft.SystemKind=H5057SystemKind.ConstantVolumeProcess;draft.AirTreatmentMode=NormativeVentilationDraft.AirTreatmentModeChoice.HEATING_HUMIDIFICATION_COOLING;draft.AirflowMode=NormativeVentilationDraft.AirflowModeChoice.CUSTOM;draft.DesignAirFlowCubicMetresPerHour=940;draft.HeatRecoveryMode=NormativeVentilationDraft.HeatRecoveryModeChoice.SENSIBLE;draft.HeatRecoveryTemperatureEfficiency=.5;draft.HeatRecoveryMoistureEfficiency=0;
// Explicit physical choices for the synchronized common CAV source domain.
// The generic mechanical ventilation preset inherits summer bypass otherwise.
draft.SummerBypassAvailable=false;
Edit(manager,"SaveBuildingAhu",draft);_=Solve(manager,"air-template");
var pump=new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator,H5058PumpValveKind.ThrottleOnOff,H5058PumpComponent.CentralAirCooler);
var equipment=new EawCoolingPhysicalEquipment(20){RltOnlyBranch=new(H5058RltCoolingMediumKind.ChilledWater6_12,H5058HumidityRequirement.WithTolerance,H5058AirDistributionKind.InsideConditionedInsulated,H5058DistributionLocation.InsideBuilding,true,pump){HourlyCompressorEer=3}};
Edit(manager,"SetCoolingPhysicalEquipment",equipment);
var cold=Solve(manager,"rlt-only");Check(!cold.IsPlaceholder,"ordinary RLT-only plant");
var cId=cold.Systems!.Cooling.Single().Data!.Generator.Machine.Id;
Check(cold.Systems.Cooling.Single().Data!.CoreDefinition.CoolingTopology==H5058CoolingTopology.RltOnly,"no dummy static cooling in authored plant");
Edit(manager,"SetNativeAhuInventory",string.Join(";",networks.Select(n=>n.AhuId+"|"+n.EquipmentSource+"|"+string.Join(",",byAhu[n.AhuId])+"|1.2|.000279|.68|500|300|.7|.65|.8|1|false|SOURCE_VERIFIED|1000|800|1|-3|SOURCE_VERIFIED|"+source+"|true")));
Edit(manager,"SetNativeNetworkInventory",JsonSerializer.Serialize(networks));
Edit(manager,"SetNativeCo2ZoneInventory",string.Join(";",ids.Select(z=>z+"|150|1.2|600|"+source)));
// R2 one common chilled-water pump, not per-AHU local circulators. Water-side coil rating remains explicit.
var heater=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,H5057AirDistributionLossKind.InsideConditionedZone,1,.95,SourceInputsClosed:true,SourceNote:source+": explicit inside-zone duct/transfer classification");
var roomPaths=cold.CanonicalTechnicalSystems!.Topology.Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating).ToArray();
var heatNetwork=new Roster.CommonHeatingNetwork(hId,hId+":PLANT",hId+":COMMON-HEATING-PUMP",.10,16,4,
    ids.Select(z=>new Roster.HeatingDestination(z,roomPaths.Single(p=>p.ZoneId.Value==z).CircuitIds.Single(),5,.25,.25,.25)).ToArray(),"CALCULATED_H5056_HEATING_PERIOD")
    {
        // Explicit new synthetic test-equipment choices, not normative defaults
        // or inferred measurements of an existing boiler.
        BoilerInstallation=new H5056PhysicalBoilerInstallation(H5056BoilerPlacement.Unconditioned,false,
            H5056AuxiliaryBurnerFanType.GasOrOil,H5056AuxiliaryComponentAge.From2004,source+":declared synthetic boiler installation"),
        YearRoundAvailable=true,CircuitControlMode=H5056HeatingCircuitControlMode.Sliding
    };
var coldPump=new Roster.CommonCoolingPump(cId,cId+":PLANT",cId+":COMMON-RLT-PUMP");
// Distinct physical and normative calendars; no H5056 dHeiz or normative humidity closure assumed.
var passport=new ProfileBoundaries.Passport(air.Select(a=>a with{NormativeAirHeating=heater,ActiveSections=new(new(hId,21,6,2),new(cId,22,6,7,2,800,1000,.001163,10,.15,.008)){ElectricSteam=new(.008,15,5,6),CoolingCatalog=a.AhuId=="AHU-A"?new(cId,H5058Refrigerant.R407C,H5058CompressorKind.PistonScroll,H5058CoolingWaterTemperaturePair.C40_45,H5058ChilledWaterTemperaturePair.C6_0,H5058PartLoadControlKind.PistonScrollMultistageII,H5058CoolingWaterOperationKind.ConstantDry,H5058HeatRejectionKind.Dry,H5058CoolingOperatingTimeKind.YearRound):null,HeatingNetwork=a.AhuId=="AHU-A"?heatNetwork:null,CoolingPump=a.AhuId=="AHU-A"?coldPump:null}}).ToArray());
var persisted=ProfileBoundaries.Save(passport);
Check(ProfileBoundaries.Save(ProfileBoundaries.Parse(persisted)!)==persisted,"physical source passport roundtrip");
Edit(manager,"SetProfileSources",persisted);
var plan=Solve(manager,"M01-managed-model");
Check(!plan.IsPlaceholder,"M01 managed ordinary authoring model");
Check((bool)Edit(manager,"CanEditEquipmentProperty","Generation","HeatingGeneratorNominal")!,"shared physical boiler rating editable");
Edit(manager,"EditEquipmentProperty","Generation","HeatingGeneratorNominal",20d);
plan=Solve(manager,"M01-rated-model");
Check(!plan.IsPlaceholder,"rated M01 ordinary authoring model");
var systems=plan.Systems!;
Check(systems.Ventilation.Count==4&&systems.Ventilation.All(v=>v.CoreVentilation is {SummerBypassAvailable:false,NightVentilationAvailable:false}),
    "all four ordinary ventilation branches preserve explicit no-bypass and no-night physical configuration");
var roster=Roster.ValidateAuthoringResolved(systems,ids)!;
Check(roster.Branches.Count==2&&roster.Heating.Count==1&&roster.Cooling.Count==1,"two physical AHUs, shared exact heat and cold");
Check(roster.Branches.All(b=>b.Heating.Humidifier is {Evaporative:false,AfterHeating:true,AtomizationPump:null}),"two actual downstream electric steam sections");
Check(systems.PhysicalProfileSources!.Air!.All(a=>a.ActiveSections!.ElectricSteam==new Roster.ElectricSteamSection(.008,15,5,6)),"exact installed electric steam physical ratings");
var invalidSteam=passport with{Air=passport.Air!.Select(a=>a with{ActiveSections=a.ActiveSections! with{ElectricSteam=new(.008,15,5,0)}}).ToArray()};
Hold(()=>Roster.ResolveTopology(invalidSteam,ids,systems.NativeAhus),"invalid zero-power steam rejected");
Hold(()=>Roster.Resolve(systems.PhysicalProfileSources,ids,systems.NativeAhus),"old grouped hourly trial rejects steam");
Check(roster.Cooling[cId].NominalKw==20&&roster.Cooling[cId].Eer==3,"explicit actual chiller rating and separate hourly EER");
var cooling=systems.Cooling.Single().Data!.CoreDefinition;
var machineR2=cooling.GeneratorMachines!.Single();
Check(machineR2.Id==cId&&machineR2 is {Refrigerant:H5058Refrigerant.R407C,CompressorKind:H5058CompressorKind.PistonScroll,CoolingWaterTemperatures:H5058CoolingWaterTemperaturePair.C40_45,ChilledWaterTemperatures:H5058ChilledWaterTemperaturePair.C6_0,PartLoadControlKind:H5058PartLoadControlKind.PistonScrollMultistageII,CoolingWaterOperation:H5058CoolingWaterOperationKind.ConstantDry,RltHeatRecoveryPresent:true,DeclaredEnergyEfficiencyRatio:null,UseNormativeDefaults:true},"exact R2 catalog machine identity and selectors");
Check(cooling is {HeatRejectionKind:H5058HeatRejectionKind.Dry,CoolingOperatingTimeKind:H5058CoolingOperatingTimeKind.YearRound,DeclaredMonthlyRatedEer:null,UseNormativeGenerationDefaults:true},"explicit dry rejection/year-round availability; no normative EER override");
var eer7=H5058NormativeDefaults.WaterCooledEer(machineR2.Refrigerant,machineR2.CompressorKind,machineR2.CoolingWaterTemperatures,machineR2.ChilledWaterTemperatures);
var table9=H5058GenerationCatalog.WaterCooledPartLoad(machineR2.PartLoadControlKind,true,true,machineR2.CoolingWaterOperation);
Check(eer7==3&&table9.PartLoadFactor==1.27&&table9.HeatRejectionPartLoadFactor==.08,"Table 7/9 exact selected numerical coefficients");
Save("M01-R2-cooling-characteristics",new{Machine=machineR2,Table7Eer=eer7,Table9=table9,cooling.CoolingOperatingTimeKind,cooling.RltPumpCircuit,HourlyEer=roster.Cooling[cId].Eer,Status="CHARACTERISTICS_ONLY_NOT_MONTHLY_SETTLEMENT"});
var staticFinal=systems.ZoneManagerFinalDefinitions!;
var boundPump=H5058CoolingCalculator.ResolveCommonRltPump(staticFinal.Cooling.Single());
Check(boundPump.Id==coldPump.PumpId&&boundPump.ZoneId is null&&boundPump.Circuit==cooling.RltPumpCircuit&&staticFinal.Cooling.Single().RltPumpCircuit is null,
    "ordinary immutable H5058 definition binds exactly one physical common pump without duplicate circuit");
Check(staticFinal.Rlt.Count==4&&staticFinal.Rlt.All(r=>r.UseLoadResolvedKvsCharacteristics&&r.UseCatalogSiteClimateConversion&&
    r.SharedFanOwner?.CommonCavCalendar is not null&&!r.SourceInputsClosed),
    "ordinary immutable H5057 definition selects actual climate characteristics without promoting shared source closure");
Save("M01-R2-monthly-source-bindings",new{Status="STATIC_BINDINGS_NOT_SETTLEMENT",Pump=boundPump,Rlt=staticFinal.Rlt});
Check(systems.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single() is {RatedThermalPowerKilowatts:20,DeclaredAvailablePowerAtDesignPointKilowatts:20,ConversionEfficiency:.9},"explicit actual gas nameplate, availability and efficiency");
Check(systems.PhysicalFanCoils is null,"no static terminal authored");
var graph=plan.CanonicalTechnicalSystems!;
Check(graph.Topology.IsTopologicallyResolved&&graph.CanonicalModel.GeneratorUnits.Select(g=>g.Id).ToHashSet().SetEquals(new[]{hId,cId}),"canonical two physical generator identities");
Check(graph.CanonicalModel.Circuits.Count(c=>c.TechnologyId=="AHU.WATER_TO_AIR_COIL")==4,"four physical coil circuits");
Check(graph.Topology.Paths.All(p=>p.IsComplete&&p.GeneratorUnitIds.Count==1),"one generator per resolved service path");
Check(graph.Topology.Paths.Count(p=>p.Service==EawTechnicalService.AirHeating)==4&&graph.Topology.Paths.Count(p=>p.Service==EawTechnicalService.AirCooling)==4,"air heating and cooling independently connected for all four zones");
Check(graph.Topology.Paths.Where(p=>p.Service==EawTechnicalService.AirHeating||p.Service==EawTechnicalService.SpaceHeating).All(p=>p.GeneratorUnitIds.Single()==hId)&&graph.Topology.Paths.Where(p=>p.Service==EawTechnicalService.AirCooling).All(p=>p.GeneratorUnitIds.Single()==cId),"exact hot/cold physical identities");
Check(!graph.Topology.Paths.Any(p=>p.Service==EawTechnicalService.SpaceCooling),"no static cooling path");
Check(plan.BuildingOwnershipView is {HasOwnershipConflicts:false},"single physical equipment ownership");
CanonicalGroupGraph.ValidateDeclaredCommonNetworks(graph.CanonicalModel,systems);
Check(roster.Branches.All(b=>b.Cooling.Hydronic is null),"one common cooling pump; no competing local coil circulators");
Check(heatNetwork.Destinations.Sum(d=>d.MainFraction*heatNetwork.MainMetres)==16&&heatNetwork.Destinations.Sum(d=>d.RiserFraction*heatNetwork.RiserMetres)==4&&heatNetwork.Destinations.Sum(d=>d.PumpRecoveryFraction)==1,"conserved common main/riser lengths and pump destination shares");
Save("M01-R2-common-network",new{Heating=heatNetwork,Cooling=coldPump,Status="PHYSICAL_AUTHORED_NETWORK_ONLY",Runtime="CALCULATED_H5056_H5058_PERIODS_REQUIRED",NoEnergyVector=true});
var ownerData=AhuNormativeProjection.BindOrdinaryOwners(systems);
Check(ownerData["AHU-A"].DesignAirFlowCubicMetresPerHour==500&&ownerData["AHU-B"].DesignAirFlowCubicMetresPerHour==440,"exact physical 500/440 m3/h owner totals");
Check(ownerData.Values.All(x=>x.Humidifier is {Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance}&&!x.SourceInputsClosed),"exact typed steam classification without common treatment closure");
Check(ownerData.Values.All(x=>x.AirHeating==heater),"explicit indirect inside-zone heating classification");
Check(ownerData.Values.All(x=>x.NormativeCavCalendar is not null&&x.CommonCavCalendar is not null&&x.NormativeCavCalendar.SourceId!=x.CommonCavCalendar.SourceId),"independent normative calendar materialized on both owners");
Hold(()=>Roster.ValidateAuthoringResolved(systems with{Cooling=[]},ids),"missing chiller rejected");
// The separate graph-only entry invokes the real EPB Model gate; Create itself must remain strict.
// Native GH document Write/Read is compiled out of the managed API-stub build.
// Exercise the actual persisted passport codec and the ordinary editor rebind;
// native document persistence remains a separate Windows/Rhino acceptance test.
var roundtripPassport=ProfileBoundaries.Save(ProfileBoundaries.Parse(ProfileBoundaries.Save(systems.PhysicalProfileSources!))!);
Check(roundtripPassport==persisted,"resolved physical passport persisted without mutation");
Edit(manager,"SetProfileSources",roundtripPassport);
var roundtrip=Solve(manager,"M01-roundtrip");
Check(!roundtrip.IsPlaceholder&&EawFingerprint.Of(roundtrip.CanonicalTechnicalSystems!.CanonicalModel)==EawFingerprint.Of(graph.CanonicalModel),"exact graph after managed passport roundtrip and ordinary rebind");
// Local DHW exact inputs; validate on actual ordinary gas heating rows before the shared host boundary.
var localRaw=string.Join(";",ids.Select(z=>z+"|DHW-"+z+"|3.5|SingleLever|FlatRate"));
var localDhw=LocalElectricDhwAuthoring.Materialize(localRaw,ids);
var localRoster=LocalElectricDhwAuthoring.ValidateRoster(localDhw,zoneIds);
Check(localRoster.Count==4&&localRoster.Values.All(w=>w.Generator.RatedPowerKilowatts==3.5&&w.AuthoredLossInput!.DistributionLengthMetres==0),"four distinct explicit local instantaneous electric DHW declarations");
Check(LocalElectricDhwAuthoring.TryBindDefinitions(systems.Heating,localDhw,out var localDefinitions)&&localDefinitions.Count==4&&localDefinitions.All(d=>d.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric}),"exact local DHW typed H5056 definition binding on ordinary gas heating");
Hold(()=>LocalElectricDhwAuthoring.Materialize(localRaw.Replace("DHW-Z2","DHW-Z1"),ids),"duplicate local DHW device rejected");
Hold(()=>LocalElectricDhwAuthoring.Materialize(localRaw.Replace("|3.5|","|0|"),ids),"zero DHW rating rejected");
Hold(()=>LocalElectricDhwAuthoring.Materialize(string.Join(";",localRaw.Split(';').Take(3)),ids),"missing DHW zone rejected");
Save("M01-R2-local-dhw-declarations",new{Status="TYPED_PHYSICAL_DECLARATION_ONLY",Rows=localDhw,Definitions=localDefinitions,OfficeDhwWhPerM2Day=dhwWh,NoStatutoryResult=true});
Edit(manager,"SetLocalElectricDhw",localRaw);
var full=Solve(manager,"M01-R2-DHW-ordinary-attempt");
if(requireLocalDhw)
{
    Check(!full.IsPlaceholder,"strict R2 ordinary model including independent local electric DHW must resolve");
    plan=full;systems=plan.Systems!;graph=plan.CanonicalTechnicalSystems!;
    var exactDhw=LocalElectricDhwAuthoring.ValidateRoster(systems.Dhw,zoneIds);
    Check(exactDhw.Count==4&&graph.CanonicalModel.GeneratorUnits.Count==6&&exactDhw.All(kv=>graph.CanonicalModel.GeneratorUnits.Any(g=>g.Id==kv.Value.Generator.PhysicalOwnerId&&g.Services==EawTechnicalService.DomesticHotWater)),"four dedicated DHW generator identities in real ordinary graph");
    // Exercise the same physical-owner binding used by PrepareNativeRequest and
    // the existing DHW operator on actual ordinary graph/definitions, not a
    // synthetic generator graph. This is a component prebalance, not M01 Calculate.
    var bound=BuildingModelComponentRuntime.BindDeclaredCommonHeatingOwner(systems,graph.CanonicalModel,
        systems.ZoneManagerFinalDefinitions!.HeatingDhw);
    Check(bound.Count==4&&bound.All(d=>d.NativeGeneratorIdentity is {ServesHeating:true,ServesDhw:false} h&&
        h.SystemId==heatNetwork.PlantId&&h.GeneratorId==hId&&d.GeneratorClassification is {NominalPowerKilowatts:20,AutomaticNominalPower:false}&&
        d.DhwTopology?.LossInput.DistributionAndRiserApplicable==false),"actual common boiler ID and nameplate plus independent DHW boundary");
    var commonHeating=BuildingModelComponentRuntime.BindDeclaredCommonMonthlySource(systems,graph.CanonicalModel,plan.ValueFingerprint)
        ??throw new InvalidOperationException("Missing ordinary common monthly heating source");
    Check(commonHeating.ModelFingerprint==plan.ValueFingerprint&&commonHeating.GeneratorId==hId&&commonHeating.PlantId==heatNetwork.PlantId&&
        commonHeating.PumpId==heatNetwork.PumpId&&commonHeating.YearRoundAvailable&&commonHeating.Destinations.Count==4&&
        bound.All(d=>d.GeneratorClassification?.BoilerInstallation==heatNetwork.BoilerInstallation&&
            d.HeatingDistributionAuthoring?.CircuitControlMode==H5056HeatingCircuitControlMode.Sliding),
        "ordinary common heating request transports explicit boiler installation and sliding control");
    Save("M01-R2-common-heating-request",new{Status="ACTUAL_AUTHORED_NETWORK_TRANSPORT_NOT_CALCULATED",Source=commonHeating,Definitions=bound});
    var repository=new At2025ClimateDataRepository();
    var profilesService=new At2025UsageProfileService(repository);
    var climateService=new At2025ClimateService(repository);
    var waterInputs=building.Zones.Select(z=>{
        var u=plan.IndoorConditionsByZoneId[z.ZoneId];
        var zone=new EawUseZone(new ZoneId(z.ZoneId),z.ZoneId,new UsageProfileId(u.ProfileId),
            z.FloorAreaM2,z.VolumeM3,ConstructionMassClass.ExplicitHeatCapacity,null,true,true){ProfileOverrides=u.ProfileOverrides};
        var definition=bound.Single(d=>d.ZoneId==zone.Id);
        var device=exactDhw[zone.Id];
        var physicalId=device.Generator.PhysicalOwnerId!;
        // Resolve via the actual declared physical device, not the zone in the
        // generator-scope field. The independent zone field is checked as well.
        var circuit=graph.CanonicalModel.Circuits.SingleOrDefault(c=>
            c.Id==LocalElectricDhwAuthoring.CircuitId(physicalId)&&
            c.Services==EawTechnicalService.DomesticHotWater&&c.ScopeReferenceId==physicalId&&c.DetailedModelId==z.ZoneId)
            ??throw new InvalidOperationException("Missing exact ordinary local DHW generator/zone boundary: "+physicalId+" / "+z.ZoneId);
        return new H5056LocalElectricDhw.Input(zone,zone.ResolveUsageProfile(profilesService),definition,
            IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry.B8110ReferenceGeometryConventions.ReferenceFloorAreaFromGrossFloorArea(z.FloorAreaM2),
            new(zone.Id,physicalId,circuit.Id,device.SourceNote));
    }).ToArray();
    foreach(var climate in new[]{climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Reference,null,null)),
        climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Site,67612,750))})
    {
        var water=H5056LocalElectricDhw.Calculate(graph.CanonicalModel,waterInputs,climate.MonthlyOutdoorTemperatureCelsius.ToArray());
        Check(water.Count==4&&water.All(w=>w.SourceInputsClosed&&w.CapacityCompatible&&w.Electricity.AnnualSum>0&&
            w.Losses.DistributionLosses.AnnualSum==0&&w.Losses.StorageLosses.AnnualSum==0),
            "actual ordinary local electric DHW calculation "+climate.Basis);
        Check(Math.Abs(water.Sum(w=>w.PreBalance.UsefulDhwHeatDemandKilowattHours.AnnualSum)-484.2)<1e-8,
            "actual four-zone OFFICE useful DHW reference-area/timebase "+climate.Basis);
        Save("M01-R2-local-dhw-"+climate.Basis,new{Status="ORDINARY_PHYSICAL_GRAPH_COMPONENT_CALCULATION_NOT_M01",Climate=climate.Basis,Rows=water});
    }
}
else
{
    // Combined checkout: the explicit host binding must now materialize the real
    // local DHW graph. The original isolated-branch negative remains in its parent.
    Check(!full.IsPlaceholder,"integrated Stage-D host resolves explicit gas/local electric DHW");
    Check(full.CanonicalTechnicalSystems!.CanonicalModel.GeneratorUnits.Count==6 &&
        LocalElectricDhwAuthoring.ValidateRoster(full.Systems!.Dhw,zoneIds).Count==4,
        "integrated Stage-D host retains four distinct local DHW owners");
    Save("M01-R2-host-graph",new{Status="HOST_MATERIALIZED_NOT_CALCULATED",Graph=full.CanonicalTechnicalSystems!.CanonicalModel,Dhw=full.Systems!.Dhw});
    Edit(manager,"SetDefaultDhw","NOT_INSTALLED");plan=Solve(manager,"M01-R2-graph-probe-restored");
    Check(!plan.IsPlaceholder&&EawFingerprint.Of(plan.CanonicalTechnicalSystems!.CanonicalModel)==EawFingerprint.Of(graph.CanonicalModel),"restoring graph-only probe preserves identity");
}
var src=new EpbSourceReference("M01-F01","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture,Note:"New reduced physical geometry; no normative result expected.");
var climateDa=new GH_TestDataAccess().WithInput(0,"AT_NORMATIVE").WithInput(2,67612).WithInput(3,750.0);
new ClimateComponent().TestSolve(climateDa);
var modelDa=new GH_TestDataAccess().WithInput(0,climateDa.Data[0]!).WithInput(1,building).WithInput(2,BuildConstruction(building,src)).WithInput(3,plan);
// Verify the typed ordinary Zone Manager numerical adapter before crossing the
// Master-owned execution boundary. A valid graph is not numerical admission.
Check(plan.CanonicalH505xNumericalAdapter?.GroupedCanonicalGraph is not null &&
    EawFingerprint.Of(plan.CanonicalH505xNumericalAdapter.GroupedCanonicalGraph)==EawFingerprint.Of(graph.CanonicalModel),
    "ordinary Zone Manager numerical adapter transports exact grouped graph");
Save("M01-materialized-inputs",new{Status=requireLocalDhw?"ORDINARY_R2_ZONE_MANAGER":"R2_GRAPH_PROBE_DHW_HOST_HOLD",Building=building,Plan=plan,HeatingGeneratorId=hId,CoolingGeneratorId=cId,NormativeBranchFlowM3H=required,OfficeDhwWhPerM2Day=dhwWh,NativeRhino="NOT_RUN"});
try{new EpbModelComponent().TestSolve(modelDa);}
catch(InvalidOperationException ex)
{
    Save("M01-epb-boundary",new{Status="BLOCKED",Gate=ex.Message,Summary=modelDa.Data.GetValueOrDefault(1),Diagnostics=(modelDa.Data.GetValueOrDefault(2) as EawDiagnosticsGoo)?.Value.Entries});
    Save("M01-model-result",new{checks,Status="MANAGED_GRAPH_ONLY",HeatingGeneratorId=hId,CoolingGeneratorId=cId,NormativeCalendar="MATERIALIZED",EpbModelHandoff="BLOCKED",NormativeCalculation="NOT_ADMITTED",NativeRhino="NOT_RUN"});
    Console.WriteLine($"M01 MANAGED GRAPH PASS {checks}/{checks}; EPB Model handoff BLOCKED");
    throw;
}
var goo=modelDa.Data.GetValueOrDefault(0) as EawModelGoo;
var model=goo?.Value;
Save("M01-epb-boundary",new{Status="RETURNED",Summary=modelDa.Data.GetValueOrDefault(1),Diagnostics=(modelDa.Data.GetValueOrDefault(2) as EawDiagnosticsGoo)?.Value.Entries,Resolved=model?.ResolvedEpbModel?.IsResolved,Graph=model?.CanonicalH505xNumericalAdapter?.GroupedCanonicalGraph});
Check(model is {IsAuthoringReady:true,IsPlaceholder:false,AuthoringRoute:"AT_NORMATIVE",CoreProject:not null}&&
    EawFingerprint.Of(model.CanonicalH505xNumericalAdapter!.GroupedCanonicalGraph)==EawFingerprint.Of(graph.CanonicalModel),
    "strict ordinary native MONTHLY EPB Model transports exact graph");
return goo!;
    }

static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source)
    {DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var c=new EpbOpaqueConstruction("C","fixture wall",new IEpbConstructionLayer[]{layer},source);
    var perf=Performance(0.5,source);
    var external=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    var inter=new EawAssignedOpaqueConstruction(EawConstructionRole.InternalWall,"INT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.0,"AdjacentZone",source);
    var fperf=new EpbFenestrationThermalPerformance("FIX",EpbFenestrationProductKind.Window,
        1.2,null,null,1.1,1.3,.04,null,EpbThermalTransmittanceSourceKind.ProjectOverride,
        source,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
    var win=new EawAssignedWindowConstruction(EawConstructionRole.Window,"WIN",fperf,
        .55,.70,.80,"Outdoors",source);
    var ov=new EawWindowEnvelopeOverride("O1",ActivatedSolarEnergyTransmittance:.12,
        SolarProtectionType:"EXTERNAL",SolarProtectionHourlyControl:"ISO_REFERENCE_IRRADIANCE")
        {ActivatedDaylightTransmittance=.10};
    return ConstructionAssignmentMaterializer.Create(model,new[]{external,inter},win);
}

static EpbConstructionThermalPerformance Performance(double u,EpbSourceReference source)
{
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0,u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
}
}
