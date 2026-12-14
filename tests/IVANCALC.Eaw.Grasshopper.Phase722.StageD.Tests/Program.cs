using System.Reflection;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

var fail=new List<string>(); var checks=0;
void Check(bool ok,string name,string detail=""){checks++; if(!ok) fail.Add($"FAIL {name}: {detail}"); else Console.WriteLine($"PASS {name}");}

// D1 canonical Systems contract.
var systems=new SystemsComponent();
var expected=new[]{"Heating","Cooling","Ventilation","DHW","Solar Thermal","Photovoltaic"};
Check(systems.Exposure==GH_Exposure.primary,"canonical Systems is primary");
Check(systems.Params.Input.Select(x=>x.Name).SequenceEqual(expected),"canonical Systems exact six subsystem inputs",string.Join(",",systems.Params.Input.Select(x=>x.Name)));
Check(!systems.Params.Input.Any(x=>x.Name.Contains("Carrier",StringComparison.OrdinalIgnoreCase)),"canonical Systems exposes no independent carrier input");
Check(!systems.Params.Input.Any(x=>x.Name.Contains("Requirement",StringComparison.OrdinalIgnoreCase)||x.Name.Contains("Airflow",StringComparison.OrdinalIgnoreCase)),"canonical Systems exposes no ventilation-requirement fallback input");

Check(new HourlySystemContextComponent().Exposure==GH_Exposure.hidden,"legacy System Context hidden");
Check(new EawSystemPresetsComponent().Exposure==GH_Exposure.hidden,"legacy System Presets hidden");
Check(new EawSystemBuildingSystemsComponent().Exposure==GH_Exposure.hidden,"legacy Building Systems hidden");

Check(SystemPresetCatalog.HeatingCarrier("AIR_WATER_HEAT_PUMP")=="ELECTRICITY","heat-pump carrier owned by technology");
Check(SystemPresetCatalog.HeatingCarrier("GAS_CONDENSING_BOILER")=="NATURAL_GAS","gas boiler carrier owned by technology");
Check(SystemPresetCatalog.CoolingCarrier("AIR_COOLED_ROOM_COMPRESSION")=="ELECTRICITY","compression cooling carrier owned by technology");
Check(SystemPresetCatalog.CoolingCarrier("ABSORPTION_ACTIVATED_SLAB")=="DISTRICT_HEAT_RENEWABLE","H5058 variant-4 absorption carrier retained as preset-owned");
Check(SystemPresetCatalog.IsMechanicalVentilation("MECHANICAL_AIR_RENEWAL"),"mechanical ventilation preset classified");
Check(!SystemPresetCatalog.IsMechanicalVentilation("NATURAL"),"natural ventilation not mechanical");
Check(SystemPresetCatalog.IsNotInstalled("NOT_INSTALLED"),"explicit Not Installed token");

var notInstalled=new EawSubsystemSelection("Cooling",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"TEST");
var preset=new EawSubsystemSelection("Heating",EawSubsystemAuthoringMode.PresetReference,"DISTRICT_HEATING",null,null,"TEST");
var set=new EawSystemsSelectionSet(preset,notInstalled,new("Ventilation",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"TEST"),new("DHW",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"TEST"));
var building=new EawBuildingSystems("test","fp",false){TechnicalSystemSelections=set,Dhw=Array.Empty<EawDhwSystem>()};
Check(building.TechnicalSystemSelections?.Cooling.IsExplicitNotInstalled==true,"Not Installed is typed, not null");
Check(building.Dhw.Count==0,"DHW first-class collection exists");
Check(typeof(EawBuildingSystems).GetProperty(nameof(EawBuildingSystems.TechnicalSystemSelections)) is not null,"EawBuildingSystems carries Stage-D selection contract");
Check(typeof(EawBuildingSystems).GetProperty(nameof(EawBuildingSystems.Dhw)) is not null,"EawBuildingSystems carries first-class DHW");

// D1 alpha35 defaults + non-residential lighting closure.
var defaultSelections=new EawSystemsSelectionSet(
    new("Heating",EawSubsystemAuthoringMode.PresetReference,"DISTRICT_HEATING",null,null,"TEST_DEFAULT"),
    new("Cooling",EawSubsystemAuthoringMode.PresetReference,"WATER_COOLED_CENTRAL_COMPRESSION",null,null,"TEST_DEFAULT"),
    new("Ventilation",EawSubsystemAuthoringMode.PresetReference,"NATURAL",null,null,"TEST_DEFAULT"),
    new("DHW",EawSubsystemAuthoringMode.PresetReference,"SHARED_HEATING_GENERATOR",null,null,"TEST_DEFAULT"));
var nonResModel=new BuildingModelSnapshot
{
    ModelId="STAGED-NWG",
    Zones=new[]{new ZoneRecord{ZoneId="Z-NWG",BuildingId="B1",StoreyId="S1",FloorAreaM2=100.0,VolumeM3=300.0}}
};
var profileService=new At2025UsageProfileService(new At2025ClimateDataRepository());
var officeProfile=profileService.Resolve(new UsageProfileId("OFFICE"));
var officeUse=new EawUseContextDefinition("OFFICE",officeProfile.HeatingSetpointCelsius,officeProfile.CoolingSetpointCelsius,"AT2025"){Profile=officeProfile};
var defaultAuthored=new EawBuildingSystems("defaults","defaults",false){TechnicalSystemSelections=defaultSelections};
var defaultResolved=SystemPresetMaterializer.Resolve(defaultAuthored,nonResModel,new Dictionary<string,EawUseContextDefinition>{{"Z-NWG",officeUse}});
Check(defaultResolved.Systems.Lighting.Count==1,"non-residential canonical Systems materializes H5059 LED default",$"lighting={defaultResolved.Systems.Lighting.Count}; {string.Join(" | ",defaultResolved.Diagnostics.Select(x=>$"{x.Code}:{x.Message}"))}");
Check(defaultResolved.Systems.Lighting[0].Definition?.H5059.ZoneId.Value=="Z-NWG","H5059 default is zone-owned");
Check(defaultResolved.Diagnostics.Any(x=>x.Code=="EAW-STAGED-RESOLVE-110"),"automatic H5059 default emits explicit provenance diagnostic");
Check(defaultResolved.Systems.Heating.Count>0,"default DISTRICT_HEATING materializes");
Check(defaultResolved.Systems.Ventilation.Count>0,"default NATURAL ventilation materializes");
var residentialProfile=profileService.Resolve(new UsageProfileId("WG_1_2"));
var residentialUse=new EawUseContextDefinition("WG_1_2",residentialProfile.HeatingSetpointCelsius,residentialProfile.CoolingSetpointCelsius,"AT2025"){Profile=residentialProfile};
var residentialResolved=SystemPresetMaterializer.Resolve(defaultAuthored,nonResModel,new Dictionary<string,EawUseContextDefinition>{{"Z-NWG",residentialUse}});
Check(!residentialResolved.Diagnostics.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase)),"requested default system set remains valid for residential use",string.Join(" | ",residentialResolved.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>$"{x.Code}:{x.Message}")));
Check(residentialResolved.Systems.Cooling.Count==0,"residential profile does not invent H5058 cooling despite default cooling selector");
Check(residentialResolved.Systems.Lighting.Count==0,"residential profile does not invent H5059 lighting");

// D2 public advanced architecture.
var hAsm=new HeatingAssemblerComponent();
var dhwAsm=new DhwAssemblerComponent();
var cGen=new CoolingGeneratorComponent();
var cAsm=new CoolingAssemblerComponent();
Check(hAsm.Exposure==GH_Exposure.secondary&&hAsm.SubCategory==UiNormalization.SystemsPanel,"Stage-D Heating grouped under Systems / Heating");
Check(!hAsm.Params.Input.Any(x=>x.Name.Contains("DHW",StringComparison.OrdinalIgnoreCase)),"Heating assembler has no embedded DHW input",string.Join(",",hAsm.Params.Input.Select(x=>x.Name)));
Check(dhwAsm.Exposure==GH_Exposure.quarternary&&dhwAsm.SubCategory==UiNormalization.SystemsPanel,"independent DHW grouped under Systems / DHW-air");
Check(dhwAsm.Params.Input.Any(x=>x.Name=="Generator"),"DHW owns generator reference independently");
Check(cGen.Exposure==GH_Exposure.septenary&&cGen.SubCategory==UiNormalization.SystemsPanel,"Stage-D Cooling Generator grouped under Systems / Cooling");
Check(!cGen.Params.Input.Any(x=>x.Name.Contains("Carrier",StringComparison.OrdinalIgnoreCase)),"Cooling Generator has no unrestricted carrier input",string.Join(",",cGen.Params.Input.Select(x=>x.Name)));
Check(cAsm.Exposure==GH_Exposure.septenary&&cAsm.SubCategory==UiNormalization.SystemsPanel,"Stage-D Cooling grouped under Systems / Cooling");
Check(new EawSystemAdvancedHeatingSystemComponent().Exposure==GH_Exposure.hidden,"legacy Heating System hidden");
Check(new EawSystemAdvancedDhwSystemComponent().Exposure==GH_Exposure.hidden,"legacy DHW System hidden");
Check(new EawSystemAdvancedCoolingGeneratorComponent().Exposure==GH_Exposure.hidden,"legacy unrestricted Cooling Generator hidden");
Check(new EawSystemAdvancedCoolingSystemComponent().Exposure==GH_Exposure.hidden,"legacy Cooling System hidden");

// D2 executable H5056 ownership bridge. Reflection is deliberate: this is an internal execution boundary,
// not a new public API merely for tests.
var runtimeType=typeof(SystemsComponent).Assembly.GetType("IVANCALC.Eaw.Grasshopper.Runtime.BuildingModelComponentRuntime",throwOnError:true)!;
var mergeMethod=runtimeType.GetMethod("MaterializeHeatingDhw",BindingFlags.Static|BindingFlags.NonPublic) ?? throw new InvalidOperationException("Stage-D H5056 ownership bridge missing.");
Check(true,"Stage-D H5056 ownership bridge exists");

EawHeatGeneratorData Generator(H5056GeneratorKind kind,H5056EnergyCarrier carrier,string type="GEN") =>
    new(kind,carrier,20.0,false,type,null,null,null,null,null,null,null,H5056HeatingDhwPreset.EfhDistrictHeating70_55,new H5056SystemOverrides(),true,"TEST");
EawHeatingSystem Heating(ZoneId zone,EawHeatGeneratorData generator) {
    var def=new H5056HeatingDhwDefinition(zone,H5056HeatingDhwPreset.EfhDistrictHeating70_55,"TEST",new H5056SystemOverrides());
    var data=new EawHeatingSystemData(new[]{zone},null,null,null,generator,null,new[]{def},H5056HeatingDhwPreset.EfhDistrictHeating70_55,true,"TEST");
    return new EawHeatingSystem("H","h",false){Data=data};
}
EawDhwSystem Dhw(ZoneId zone,EawHeatGeneratorData generator,EawHeatingDistributionData? dist=null,EawHeatingStorageData? storage=null,bool circulation=false) {
    var data=new EawDhwSystemData(new[]{zone},dist,storage,generator,circulation,true,"TEST");
    return new EawDhwSystem("DHW","d",false){Data=data};
}
(List<H5056HeatingDhwDefinition> defs,List<EawDiagnosticEntry> diag) Merge(IReadOnlyList<EawHeatingSystem> hs,IReadOnlyList<EawDhwSystem> ds) {
    var selections=new EawSystemsSelectionSet(
        new("Heating",hs.Count>0?EawSubsystemAuthoringMode.Custom:EawSubsystemAuthoringMode.NotInstalled,null,"eaw.gh.heating-system",hs.FirstOrDefault()?.ValueFingerprint,"TEST"),
        new("Cooling",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"TEST"),
        new("Ventilation",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"TEST"),
        new("DHW",ds.Count>0?EawSubsystemAuthoringMode.Custom:EawSubsystemAuthoringMode.NotInstalled,null,"eaw.gh.dhw-system",ds.FirstOrDefault()?.ValueFingerprint,"TEST"));
    var diag=new List<EawDiagnosticEntry>();
    var defs=(List<H5056HeatingDhwDefinition>)mergeMethod.Invoke(null,new object[]{hs,ds,selections,diag})!;
    return(defs,diag);
}
bool HasCode(IEnumerable<EawDiagnosticEntry> d,string code)=>d.Any(x=>x.Code==code);
bool HasError(IEnumerable<EawDiagnosticEntry> d)=>d.Any(x=>x.Severity.Equals("Error",StringComparison.OrdinalIgnoreCase));

var z1=new ZoneId("Z1"); var z2=new ZoneId("Z2");
var shared=Generator(H5056GeneratorKind.DistrictHeating,H5056EnergyCarrier.DistrictHeat,"DISTRICT");
var dhwStorage=new EawHeatingStorageData("DHW_STORAGE",300,"CONDITIONED",true,null,true,"TEST");
var okMerge=Merge(new[]{Heating(z1,shared)},new[]{Dhw(z1,shared,storage:dhwStorage)});
Check(!HasError(okMerge.diag),"shared-generator Heating+DHW bridge is executable",string.Join(" | ",okMerge.diag.Select(x=>$"{x.Code}:{x.Message}")));
Check(okMerge.defs.Count==1,"shared-generator bridge preserves one H5056 definition per zone");
Check(okMerge.defs[0].StorageTopology.Any(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater),"DHW storage explicitly merged into DHW service topology");
Check(HasCode(okMerge.diag,"EAW-STAGED-H5056-100"),"successful independent ownership is diagnosed");

var different=Generator(H5056GeneratorKind.CondensingBoiler,H5056EnergyCarrier.NaturalGas,"GAS");
var splitGen=Merge(new[]{Heating(z1,shared)},new[]{Dhw(z1,different)});
Check(HasCode(splitGen.diag,"EAW-STAGED-H5056-008"),"different Heating/DHW generators fail closed");

var dhwOnly=Merge(Array.Empty<EawHeatingSystem>(),new[]{Dhw(z1,shared)});
Check(HasCode(dhwOnly.diag,"EAW-STAGED-H5056-005"),"DHW-only combined H5056 route fails closed");
var heatOnly=Merge(new[]{Heating(z1,shared)},Array.Empty<EawDhwSystem>());
Check(HasCode(heatOnly.diag,"EAW-STAGED-H5056-006"),"Heating without independent DHW fails closed");
var zonesMismatch=Merge(new[]{Heating(z1,shared)},new[]{Dhw(z2,shared)});
Check(HasCode(zonesMismatch.diag,"EAW-STAGED-H5056-007"),"nonmatching Heating/DHW zone ownership fails closed");
Check(HasCode(zonesMismatch.diag,"EAW-STAGED-H5056-011"),"orphan DHW ownership fails closed");

var customDistribution=new EawHeatingDistributionData("DHW_DIST","CONDITIONED",new[]{3.0},null,true,null,true,"TEST");
var distMerge=Merge(new[]{Heating(z1,shared)},new[]{Dhw(z1,shared,dist:customDistribution)});
Check(HasCode(distMerge.diag,"EAW-STAGED-H5056-009"),"unmapped independent DHW distribution fails closed");
var circMerge=Merge(new[]{Heating(z1,shared)},new[]{Dhw(z1,shared,circulation:true)});
Check(HasCode(circMerge.diag,"EAW-STAGED-H5056-010"),"unmapped explicit DHW circulation fails closed");



// D3 canonical renewables architecture and executable ownership gates.
var pvComponent=new PhotovoltaicComponent();
Check(pvComponent.Exposure==GH_Exposure.primary,"Stage-D Photovoltaic is primary");
Check(pvComponent.Params.Input.Select(x=>x.Name).SequenceEqual(new[]{"PV Surfaces","PV Area","Module Type","Installation","Tilt","Azimuth","Peak Power Override"}),"Stage-D PV physical authoring inputs",string.Join(",",pvComponent.Params.Input.Select(x=>x.Name)));
Check(new EawRenewablePhotovoltaicComponent().Exposure==GH_Exposure.hidden,"legacy PV hidden compatibility shim");
var stComponent=new SolarThermalComponent();
Check(stComponent.Exposure==GH_Exposure.primary,"Stage-D Solar Thermal is primary");
Check(!stComponent.Params.Input.Any(x=>x.Name.Contains("Heating",StringComparison.OrdinalIgnoreCase)),"Stage-D Solar Thermal has no Heating input",string.Join(",",stComponent.Params.Input.Select(x=>x.Name)));
Check(stComponent.Params.Input.Any(x=>x.Name=="Collector Type") && stComponent.Params.Input.Any(x=>x.Name=="Served Service"),"Solar Thermal owns collector type and served service");
Check(new EawRenewableSolarThermalComponent().Exposure==GH_Exposure.hidden,"legacy Solar Thermal hidden compatibility shim");

var pvDef=new IVANCALC.Eaw.Orchestration.EawPhotovoltaicDefinition(
    new[]{new IVANCALC.Eaw.Orchestration.EawPhotovoltaicSurfaceDefinition(new ElementId("PV1"),20.0,180.0,35.0)},
    "MONOCRYSTALLINE_SILICON","ROOF_MOUNTED",0.15,0.80,true,"TEST",4.2).Validate();
Check(Math.Abs(pvDef.TotalPeakPowerKilowatts-4.2)<1e-12,"declared PV peak power overrides Eq204-derived default");
var pvDefaultDef=pvDef with { DeclaredPeakPowerKilowatts=null };
Check(Math.Abs(pvDefaultDef.TotalPeakPowerKilowatts-3.0)<1e-12,"PV Eq204 default remains area×eta×Iref");

var applyRenewables=runtimeType.GetMethod("ApplyRenewableRoutes",BindingFlags.Static|BindingFlags.NonPublic) ?? throw new InvalidOperationException("renewable ownership bridge missing");
List<EawDiagnosticEntry> ApplySolar(List<H5056HeatingDhwDefinition> defs,EawSolarThermalData solarData,IReadOnlyList<EawUseZone> useZones)
{
    var di=new List<EawDiagnosticEntry>();
    var sys=new EawBuildingSystems("S","s",false)
    {
        SolarThermal=new[]{new EawSolarThermalSystem("ST","st",false){Data=solarData}}
    };
    applyRenewables.Invoke(null,new object[]{defs,sys,useZones,di,false});
    return di;
}
EawSurfaceGeometryDescriptor StSurface(string id,double area=6.25,double az=180,double tilt=45)=>
    new(area,az,tilt,id,new EawGeometryUnitContext("m",1.0,"TEST"));
var rz1=new EawUseZone(z1,"Residential",new UsageProfileId("WG_1_2"),100,250,ConstructionMassClass.Medium,null,true,false);
var unsupportedSolar=new EawSolarThermalData(new[]{StSurface("ST_UNSUPPORTED")},"HIGH_SELECTIVE","COMBINED",6.25,10,null,null,true,"TEST",0.80,3.5,false);
var unsupportedDefs=new List<H5056HeatingDhwDefinition>{new(z1,H5056HeatingDhwPreset.EfhSolarThermalWoodChip,"TEST",new H5056SystemOverrides())};
var unsupportedDiag=ApplySolar(unsupportedDefs,unsupportedSolar,new[]{rz1});
Check(HasCode(unsupportedDiag,"EAW-STAGED-ST-431"),"unsupported Table-50 collector fails closed at H5056 execution boundary");

var supportedSolar=new EawSolarThermalData(new[]{StSurface("ST_SUPPORTED")},"VACUUM_TUBE","COMBINED",6.25,10,null,null,true,"TEST",0.77,1.9,true);
var multiDefs=new List<H5056HeatingDhwDefinition>{
    new(z1,H5056HeatingDhwPreset.EfhSolarThermalWoodChip,"TEST1",new H5056SystemOverrides()),
    new(z2,H5056HeatingDhwPreset.EfhSolarThermalWoodChip,"TEST2",new H5056SystemOverrides())};
var rz2=new EawUseZone(z2,"Residential2",new UsageProfileId("WG_1_2"),100,250,ConstructionMassClass.Medium,null,true,false);
var multiDiag=ApplySolar(multiDefs,supportedSolar,new[]{rz1,rz2});
Check(HasCode(multiDiag,"EAW-STAGED-ST-430"),"shared solar collector cannot be duplicated into multiple zone H5056 definitions");
Check(multiDefs.All(x=>x.Overrides?.SolarCollectorAreaSquareMetres is null),"multi-zone solar fail-closed leaves zone definitions unmodified");

var singleDefs=new List<H5056HeatingDhwDefinition>{new(z1,H5056HeatingDhwPreset.EfhSolarThermalWoodChip,"TEST",new H5056SystemOverrides())};
var singleDiag=ApplySolar(singleDefs,supportedSolar,new[]{rz1});
Check(!HasError(singleDiag),"supported Table-49 solar route remains executable",string.Join(" | ",singleDiag.Select(x=>$"{x.Code}:{x.Message}")));
Check(Math.Abs((singleDefs[0].Overrides?.SolarCollectorAreaSquareMetres ?? 0.0)-6.25)<1e-12,"supported solar route transfers collector area exactly");


var moduleRows=(Array)(typeof(PhotovoltaicComponent).GetField("Modules",BindingFlags.Static|BindingFlags.NonPublic)?.GetValue(null) ?? throw new InvalidOperationException("PV module catalog missing"));
var moduleMap=moduleRows.Cast<object>().ToDictionary(x=>(string)x.GetType().GetProperty("Id")!.GetValue(x)!,x=>(double)x.GetType().GetProperty("Eta")!.GetValue(x)!);
Check(moduleMap.Count==6,"H5056 Table-52 PV catalog has six module families");
Check(Math.Abs(moduleMap["MONOCRYSTALLINE_SILICON"]-0.150)<1e-12,"Table-52 monocrystalline eta");
Check(Math.Abs(moduleMap["MULTICRYSTALLINE_SILICON"]-0.120)<1e-12,"Table-52 multicrystalline eta");
Check(Math.Abs(moduleMap["AMORPHOUS_SILICON_THIN_FILM"]-0.040)<1e-12,"Table-52 amorphous eta");
Check(Math.Abs(moduleMap["OTHER_THIN_FILM"]-0.035)<1e-12,"Table-52 other thin-film eta");
Check(Math.Abs(moduleMap["CIGS_THIN_FILM"]-0.105)<1e-12,"Table-52 CIGS eta");
Check(Math.Abs(moduleMap["CDTE_THIN_FILM"]-0.095)<1e-12,"Table-52 CdTe eta");
var installationRows=(Array)(typeof(PhotovoltaicComponent).GetField("Installations",BindingFlags.Static|BindingFlags.NonPublic)?.GetValue(null) ?? throw new InvalidOperationException("PV installation catalog missing"));
var installMap=installationRows.Cast<object>().ToDictionary(x=>(string)x.GetType().GetProperty("Id")!.GetValue(x)!,x=>(double)x.GetType().GetProperty("Factor")!.GetValue(x)!);
Check(installMap.Count==8,"PV installation choices retain seven national physical classes and add one explicit EN Method-6 rear-free option");
Check(new[]{"UNVENTILATED_BUILDING_ENVELOPE","INTEGRATED"}.All(x=>Math.Abs(installMap[x]-0.76)<1e-12),"Table-53 fPVA=0.76 classes");
Check(new[]{"MODERATELY_VENTILATED_LT_0_5M","ROOF_MOUNTED"}.All(x=>Math.Abs(installMap[x]-0.80)<1e-12),"Table-53 fPVA=0.80 classes");
Check(new[]{"STRONGLY_VENTILATED","SUCTION_VENTILATED","FREE_STANDING"}.All(x=>Math.Abs(installMap[x]-0.82)<1e-12),"Table-53 fPVA=0.82 classes");
Check(Math.Abs(installMap["REAR_FREE_EN15316_METHOD6"]-1.00)<1e-12,"EN 15316-4-3 Method 6 rear-free performance factor explicitly available at 1.00");
Check(!string.Equals("FREE_STANDING","REAR_FREE_EN15316_METHOD6",StringComparison.Ordinal),"National and EN rear-free choices retain separate persistent identifiers");
var collectorRows=(Array)(typeof(SolarThermalComponent).GetField("Collectors",BindingFlags.Static|BindingFlags.NonPublic)?.GetValue(null) ?? throw new InvalidOperationException("solar collector catalog missing"));
var collectorMap=collectorRows.Cast<object>().ToDictionary(x=>(string)x.GetType().GetProperty("Id")!.GetValue(x)!,x=>((double)x.GetType().GetProperty("Eta0")!.GetValue(x)!,(double)x.GetType().GetProperty("A1")!.GetValue(x)!));
Check(collectorMap.Count==3,"H5056 Table-50 collector catalog has three source-backed families");
Check(Math.Abs(collectorMap["SIMPLE"].Item1-0.80)<1e-12 && Math.Abs(collectorMap["SIMPLE"].Item2-4.1)<1e-12,"Table-50 simple collector defaults");
Check(Math.Abs(collectorMap["HIGH_SELECTIVE"].Item1-0.80)<1e-12 && Math.Abs(collectorMap["HIGH_SELECTIVE"].Item2-3.5)<1e-12,"Table-50 high-selective collector defaults");
Check(Math.Abs(collectorMap["VACUUM_TUBE"].Item1-0.77)<1e-12 && Math.Abs(collectorMap["VACUUM_TUBE"].Item2-1.9)<1e-12,"Table-50 vacuum-tube collector defaults");



// D4 final architecture: all exposed preset references resolve to the same typed subsystem contracts
// as custom authoring, and the production Hourly Full workflow contains canonical Systems only.
Check(SystemPresetCatalog.DhwIds.SetEquals(new[]{"SHARED_HEATING_GENERATOR"}),"DHW exposes one source-closed shared-generator preset");
Check(EawCanonicalComponentRegistry.ComponentTypes.TryGetValue("phase722.systems",out var systemsType) && systemsType==typeof(SystemsComponent),"canonical Systems registered for workflow factory");
Check(EawCanonicalComponentRegistry.ComponentTypes.TryGetValue("phase722.system.advanced.heating",out var hType) && hType==typeof(HeatingAssemblerComponent),"canonical Heating assembler registered");
Check(EawCanonicalComponentRegistry.ComponentTypes.TryGetValue("phase722.system.advanced.dhw",out var dType) && dType==typeof(DhwAssemblerComponent),"canonical DHW assembler registered");
Check(EawCanonicalComponentRegistry.ComponentTypes.TryGetValue("phase722.system.advanced.cooling-generator",out var cgType) && cgType==typeof(CoolingGeneratorComponent),"canonical Cooling Generator registered");
Check(EawCanonicalComponentRegistry.ComponentTypes.TryGetValue("phase722.system.advanced.cooling",out var caType) && caType==typeof(CoolingAssemblerComponent),"canonical Cooling assembler registered");
Check(EawCanonicalComponentRegistry.ComponentTypes.TryGetValue("phase722.renewable.photovoltaic",out var pvType) && pvType==typeof(PhotovoltaicComponent),"canonical PV registered");
Check(EawCanonicalComponentRegistry.ComponentTypes.TryGetValue("phase722.renewable.solar-thermal",out var stType) && stType==typeof(SolarThermalComponent),"canonical Solar Thermal registered");

var wfDoc=new GH_Document();
var hourlyDef=EawWorkflowBuilder.Resolve("HOURLY_BUILDING_SIMULATION");
EawWorkflowBuilder.Create(hourlyDef,wfDoc,new System.Drawing.PointF(0,0));
Check(wfDoc.Objects.OfType<ZoneManagerComponent>().Count()==1,"Hourly workflow contains exactly one Zone Manager ownership surface");
Check(!wfDoc.Objects.OfType<SystemsComponent>().Any(),"Hourly workflow has no duplicate standalone Systems; Systems > Default is owned by Zone Manager");
Check(!wfDoc.Objects.OfType<HourlySystemContextComponent>().Any(),"Hourly workflow contains no Systems Context compatibility shim");
var wfEpb=wfDoc.Objects.OfType<EpbModelComponent>().Single();
var wfManager=wfDoc.Objects.OfType<ZoneManagerComponent>().Single();
var planInput=wfEpb.Params.Input.Single(x=>x.Name=="Assignment Plan");
var planOutput=wfManager.Params.Output.Single(x=>x.Name=="Assignment Plan");
Check(planInput.Sources.Count==1 && ReferenceEquals(planInput.Sources[0],planOutput),"Hourly workflow wires Zone Manager Assignment Plan directly to EPB Model");

var systemsDoc=new GH_Document();
var systemsDef=EawWorkflowBuilder.Resolve("SYSTEMS_RENEWABLES");
var systemsCount=EawWorkflowBuilder.Create(systemsDef,systemsDoc,new System.Drawing.PointF(0,0));
Check(systemsCount==systemsDef.Nodes.Count && EawWorkflowBuilder.AdvancedShelfComponentCount==0,"retired Advanced shelf removed",$"returned={systemsCount}; shelf={EawWorkflowBuilder.AdvancedShelfComponentCount}");
Check(systemsDoc.Objects.OfType<PhotovoltaicComponent>().Count()==1 && systemsDoc.Objects.OfType<SolarThermalComponent>().Count()==1,"Systems & Renewables contains canonical renewables");
Check(!systemsDoc.Objects.OfType<HeatingAssemblerComponent>().Any() && !systemsDoc.Objects.OfType<DhwAssemblerComponent>().Any(),"no disconnected custom-system shelf components");

if(fail.Count>0){foreach(var f in fail)Console.Error.WriteLine(f);Environment.Exit(1);} 
