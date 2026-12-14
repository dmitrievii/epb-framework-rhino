using System.Reflection;
using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Serialization;

var root=Path.GetFullPath(args[0]);
var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects","B8110_6_2_NWG_V1","heating-1.json")));
var z=p.UseZones.Single();var zid=z.Id.Value;
var snapshot=new BuildingModelSnapshot{ModelId="REF12H16-PORT",IsValid=true,
    Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=z.ConditionedGrossVolumeCubicMetres,ZoneIds=new[]{zid}}},
    Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{zid}}},
    Zones=new[]{new ZoneRecord{ZoneId=zid,BuildingId="B",StoreyId="S",GeometryRevision="ZG",LevelIndex=0,ComponentIndex=0,ExternalKey=z.Name,VolumeM3=z.ConditionedGrossVolumeCubicMetres,FloorAreaM2=z.ConditionedGrossFloorAreaSquareMetres}},
    Boundaries=new[]{new BoundaryRecord{BoundaryId="PORT-ONLY",BuildingId="B",StoreyId="S",ZoneId=zid,GeometryRevision="BG",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=60,NetOpaqueAreaM2=60,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}}};
var manager=new ZoneManagerComponent();int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}
EawZoneAssignmentPlan Solve(){var da=new GH_TestDataAccess().WithInput(0,snapshot);manager.TestSolve(da);if(da.Data.GetValueOrDefault(0) is not EawZoneAssignmentPlan plan || plan.Systems is null)throw new Exception("Missing assignment plan: "+string.Join(";",da.Data));return plan;}
void Edit(string name,params object?[] values)=>typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(manager,values);
_=Solve();Edit("ActivateSet","Default");Edit("SetProfile",z.UsageProfileId.Value);Edit("SetMode","Systems");Edit("ActivateSet","Default");
Edit("SetSystemService","Heating","NOT_INSTALLED");Edit("SetSystemService","Cooling","WATER_COOLED_CENTRAL_COMPRESSION");Edit("SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");
var before=Solve();var beforeCooling=before.Systems!.Cooling.Single().Data!.CoreDefinition;
Check(manager.Params.Input.Count==9&&!manager.Params.Input.Any(q=>q.Name.Contains("AP Air",StringComparison.Ordinal)),"ordinary Zone Manager ports");
var humidifier=new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative,H5057HumidityRequirement.WithTolerance,H5057EvaporativeHumidifierType.RecirculatingSpray,H5057EvaporativeControlKind.SpeedControlled,6.0,SourceInputsClosed:true);
var heater=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect,H5057AirDistributionLossKind.OutsideConditionedExactSurface,.97,.94,11.0,SourceInputsClosed:true);
Edit("SetVentilationSystemKind",H5057SystemKind.VariableVolumeProcess);Edit("SetVentilationAirflow","CUSTOM",40000.0,1.0);Edit("SetVentilationAirTreatment","HEATING_HUMIDIFICATION_COOLING",32.0,16.0);
Edit("SetVentilationFans","PRESSURE_EFFICIENCY",null,null,610.0,490.0,.62,.66);Edit("SetVentilationAdvanced",true,.15,.25);Edit("SetVentilationEquipment",humidifier,heater);
var after=Solve();var air=after.Systems!.Rlt.Single().Data!;
Check(air.SystemKind==H5057SystemKind.VariableVolumeProcess&&air.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling,"VAV and air treatment materialization");
Check(air.Humidifier==humidifier&&air.AirHeating==heater,"typed humidifier and heater retained");
Check(air.SupplyPressureRisePascal==610&&air.ExtractPressureRisePascal==490&&air.SupplyFanEfficiency==.62&&air.ExtractFanEfficiency==.66,"fan pressure efficiency preserved");
Check(air.HeatingSupplyTemperatureLimitCelsius==32&&air.CoolingSupplyTemperatureLimitCelsius==16,"supply temperature limits preserved");
Check(air.GroundHeatExchangerEfficiencyHeating==.15&&air.GroundHeatExchangerEfficiencyCooling==.25,"ground heat exchanger retained");
var v=after.Systems.Ventilation.Single().CoreVentilation!;
var method=typeof(BuildingModelComponentRuntime).GetMethod("BindRltDefinitions",BindingFlags.Static|BindingFlags.NonPublic)!;
var legacy=(IReadOnlyList<H5057RltDefinition>)method.Invoke(null,new object[]{after.Systems.Rlt,new[]{v},new List<EawDiagnosticEntry>()})!;
var canonical=after.H505xCompleteAuthoring!.RltCoreDefinitions.Single();
foreach(var d in new[]{legacy.Single(),canonical}){
    Check(d.SystemKind==air.SystemKind&&d.Conditioning==air.Conditioning&&d.Humidifier==humidifier&&d.AirHeating==heater,"physical topology into H5057 definition");
    Check(d.SupplyPressureRisePascal==610&&d.ExtractPressureRisePascal==490&&d.SupplyFanEfficiency==.62&&d.ExtractFanEfficiency==.66&&d.HeatingSupplyTemperatureLimitCelsius==32&&d.CoolingSupplyTemperatureLimitCelsius==16&&d.GroundHeatExchangerHeatingEfficiency==.15&&d.GroundHeatExchangerCoolingEfficiency==.25,"all numerical fan/temperature/GHE inputs into H5057 definition");
}
Check(after.ValueFingerprint!=before.ValueFingerprint,"physical air equipment updates plan fingerprint");
var pump=beforeCooling.StaticPumpCircuit! with {DeclaredNominalElectricalPowerKilowatts=2.2,DeclaredDesignPressurePascal=125000,DeclaredDesignVolumeFlowCubicMetresPerSecond=.004};
var equipment=new EawCoolingPhysicalEquipment(160.0,pump);
Edit("SetCoolingPhysicalEquipment",equipment);var coolingPlan=Solve();var c=coolingPlan.Systems!.Cooling.Single().Data!;
Check(c.CoreDefinition.NominalCoolingCapacityKilowatts==160&&c.CoreDefinition.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.Declared,"declared cooling capacity into H5058");
Check(c.CoreDefinition.StaticPumpCircuit==pump&&c.Generator.RatedCapacityKilowatts==160,"physical pump and generator view consistent");
Check(c.CoreDefinition.RltPumpCircuit==beforeCooling.RltPumpCircuit&&c.CoreDefinition.SourceInputsClosed==beforeCooling.SourceInputsClosed,"no extra pump or source closure");
Check(coolingPlan.ValueFingerprint!=after.ValueFingerprint,"cooling equipment updates plan fingerprint");
Check(JsonSerializer.Deserialize<EawCoolingPhysicalEquipment>(JsonSerializer.Serialize(equipment))==equipment,"typed cooling equipment JSON round trip");
Check(JsonSerializer.Deserialize<H5057HumidifierDefinition>(JsonSerializer.Serialize(humidifier))==humidifier&&JsonSerializer.Deserialize<H5057AirHeatingDefinition>(JsonSerializer.Serialize(heater))==heater,"typed RLT equipment JSON round trip");
void Reject(Action a,string name){try{a();}catch(ArgumentException){Check(true,name);return;}catch(InvalidOperationException){Check(true,name);return;}catch(TargetInvocationException ex) when(ex.InnerException is ArgumentException or InvalidOperationException){Check(true,name);return;}throw new Exception("Invalid input accepted: "+name);}
Reject(()=>new EawCoolingPhysicalEquipment(-1).Validate(),"negative cooling capacity rejected");
Reject(()=>new EawCoolingPhysicalEquipment(160,pump with{DeclaredDesignPressurePascal=-1}).Validate(),"negative pump pressure rejected");
Reject(()=>new EawCoolingPhysicalEquipment(160,null,pump).Apply(beforeCooling),"pump on nonexistent RLT circuit rejected");
Reject(()=>Edit("SetVentilationEquipment",humidifier with{HumiditySetpointGramsPerKilogram=-1},heater),"invalid humidifier setpoint rejected");
Reject(()=>Edit("SetVentilationEquipment",humidifier,heater with{EmissionEfficiency=1.1}),"invalid air heater efficiency rejected");
Edit("SetCoolingPhysicalEquipment",(object?)null);Edit("ResetVentilationPhysical");var reset=Solve();
Check(reset.Systems!.Cooling.Single().Data!.CoreDefinition==beforeCooling||JsonSerializer.Serialize(reset.Systems.Cooling.Single().Data!.CoreDefinition)==JsonSerializer.Serialize(beforeCooling),"cooling reset restores original physical definition");
Check(reset.Systems.Rlt.Single().Data!.SystemKind==H5057SystemKind.AirRenewal&&reset.Systems.Rlt.Single().Data!.Humidifier?.Kind==H5057HumidifierKind.None,"air reset restores template");
Console.WriteLine($"REF12H16: {passed} PASS");
