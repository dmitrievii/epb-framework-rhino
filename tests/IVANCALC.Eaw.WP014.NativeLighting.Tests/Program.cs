using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;
using Ivancalc.Epb.En15193;

var passes=0;
void Check(bool condition,string what){if(!condition)throw new Exception("WP014 FAIL: "+what);passes++;}
void Near(double actual,double expected,double tolerance,string what)=>Check(double.IsFinite(actual)&&Math.Abs(actual-expected)<=tolerance,what+" "+actual+" vs "+expected);
void Reject(Action run,string what){try{run();}catch(ArgumentException){Check(true,what);return;}catch(InvalidOperationException){Check(true,what);return;}throw new Exception("WP014 expected HOLD: "+what);}
var source=new EpbSourceReference("WP014_FIXTURE","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var hours=args.Length>0 && int.TryParse(args[0],out var h)?h:24;
var model=BuildModel();var construction=BuildConstruction(model,source);
var use=BuildUse();
var systems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
{
    ["Z1"]=new("Z1",true,false,true,false,null,null,false,"MODEL:WP014:LIGHT",Array.Empty<string>(),
        LightingSpecificConnectedPowerWattsPerSquareMetre:8)
},Array.Empty<string>());
var resolved=EawResolvedEpbModelMaterializer.Create(construction,BuildClimate(source,hours),use,null,null,systems);
Check(resolved.IsResolved,"resolved");
var mat=EawIso52016HourlyMaterializer.Materialize(resolved);
Check(mat.IsReady,"materialized");
var n=mat.InputsByZoneId["Z1"].Boundary.Count;var init=mat.InputsByZoneId["Z1"].InitializationHours;
var events=Enumerable.Range(0,n).Select(i=>new LightingHourInput("Z1","L1","MODEL:WP014:FACTORS",
    mat.PreparedWeatherSamples[i].Timestamp.ToUniversalTime(),mat.InputsByZoneId["Z1"].Boundary.DurationSeconds[i]/3600,
    500,1,1,1,.5,0,20,0,0,.8,.3,.65)).ToArray();
var schedule=new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>
    {{"Z1",events}},"MODEL:WP014:LIGHTING");
schedule.Validate(mat);Check(true,"native EN15193 source validation");
// Strict negative controls. All must be refused before the first solver hour.
Reject(()=>new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>(),"MODEL:X").Validate(mat),"missing source zone");
Reject(()=>new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",events[..^1]}},"MODEL:X").Validate(mat),"incomplete prepared axis");
Reject(()=>new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",events}},"MODEL:X","EN15193_SECOND_ELECTRIC_LEDGER").Validate(mat),"competing electricity owner");
Reject(()=>new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",events.Select((v,i)=>i==1?v with{TimeStepHours=2}:v).ToArray()}},"MODEL:X").Validate(mat),"mismatched duration");
Reject(()=>new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",events.Select((v,i)=>i==1?v with{IntervalStartUtc=v.IntervalStartUtc.AddHours(1)}:v).ToArray()}},"MODEL:X").Validate(mat),"mismatched UTC chronology");
Reject(()=>new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",events.Select((v,i)=>i==1?v with{CircuitId="L2"}:v).ToArray()}},"MODEL:X").Validate(mat),"circuit owner reassignment");
Reject(()=>new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",events.Select((v,i)=>i==1?v with{FactorSourceId=null!}:v).ToArray()}} ,"MODEL:X").Validate(mat),"missing factor provenance");
Reject(()=>new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",events.Select((v,i)=>i==1?v with{OperationHeatRetainedInZoneFraction=-1}:v).ToArray()}},"MODEL:X").Validate(mat),"bad heat retention");
// Real ISO52016 integration and independent hand-replacement, same sequence and states.
var executed=EawIso52016HourlyExecutor.ExecuteWithTrace(mat,"WP014_NATIVE",nativeEn15193Lighting:schedule);
var receipt=executed.En15193LightingHoursByZoneId!["Z1"];
Check(receipt.Count==n,"one source owned receipt per prepared step");
foreach(var r in receipt)
{
    Near(r.OperationElectricalEnergyKwh,.25,1e-12,"operation electric");
    Near(r.StandbyElectricalEnergyKwh,.02,1e-12,"standby electric");
    Near(r.TotalElectricalEnergyKwh,.27,1e-12,"single physical electricity event");
    Near(r.ConvectiveHeatGainW,72.1,1e-10,"source convective heat");
    Near(r.RadiantHeatGainW,133.9,1e-10,"source radiant heat");
    Near(r.RetainedThermalEnergyWh,206,1e-10,"zone heat transfer only");
}
Near(executed.En15193AnnualElectricalKwhByZoneId!["Z1"],hours*.27,1e-7,"electricity annual excludes warmup");
var b=mat.InputsByZoneId["Z1"].Boundary;
var baseLighting=mat.BaseLightingHeatGainWattsByZoneId["Z1"];
var manualB=b with
{
    InternalHeatGainsWatts=Enumerable.Range(0,n).Select(i=>b.InternalHeatGainsWatts[i]-baseLighting[i]).ToArray(),
    AdditionalSystemConvectiveHeatWatts=Enumerable.Repeat(72.1,n).ToArray(),
    AdditionalSystemRadiantHeatWatts=Enumerable.Repeat(133.9,n).ToArray()
};
var manualMat=mat with{InputsByZoneId=new Dictionary<string,Iso52016HourlySolverInput>
    {{"Z1",mat.InputsByZoneId["Z1"] with{Boundary=manualB}}}};
var independent=EawIso52016HourlyExecutor.ExecuteWithTrace(manualMat,"WP014_MANUAL_REFERENCE");
var a=executed.ThermalBalance.Zones.Single().Hourly!;
var m=independent.ThermalBalance.Zones.Single().Hourly!;
for(var i=0;i<hours;i++)
{
    Near(a.SignedLoadWatts[i],m.SignedLoadWatts[i],1e-6,"full ISO signed load parity "+i);
    Near(a.AirTemperatureCelsius[i],m.AirTemperatureCelsius[i],1e-7,"full ISO air parity "+i);
    Near(a.MeanRadiantTemperatureCelsius[i],m.MeanRadiantTemperatureCelsius[i],1e-7,"existing MRT unchanged "+i);
}
var manualNoLighting=EawIso52016HourlyExecutor.ExecuteWithTrace(mat,"WP014_LEGACY_BASELINE");
Check(a.SignedLoadWatts.Zip(manualNoLighting.ThermalBalance.Zones.Single().Hourly!.SignedLoadWatts,
   (x,y)=>Math.Abs(x-y)).Any(delta=>delta>1e-4),"native EN15193 actually changes thermal demand");
// Native lighting factor from accepted R4 daylight controller, standby fixed:
var dynamicSource=events[0] with{RadiantHeatFraction=.6};
var dynamicBase=EpbLightingBridge.CalculateHours(new[]{dynamicSource})[0];
var adjusted=EawEn15193HourlyFlux.AcceptedWithDaylightControl(dynamicSource,dynamicBase,500,.75);
Near(adjusted.OperationElectricalEnergyKwh,.375,1e-12,"R4 dynamic power counted electrically");
Near(adjusted.StandbyElectricalEnergyKwh,.02,1e-12,"standby unchanged by daylight feedback");
Near(adjusted.RetainedThermalEnergyWh,(375*.8+20*.3),1e-8,"R4 retained gains agree with electrical receipt");
Reject(()=>EawEn15193HourlyFlux.AcceptedWithDaylightControl(events[0],EpbLightingBridge.CalculateHours(new[]{events[0]})[0],500,.75),
    "unqualified dynamic radiant split");
// R4 controller integration: accepted daylight tau-v must change BOTH the thermal
// gain and the single native EN15193 electricity receipt; standby is immutable.
// Use an explicitly sourced relative control, not a fabricated lux conversion.
var daylightIntent=new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.DaylightResponsive,
    500,0,"MODEL:WP014:SIA_DAYLIGHT",source)
{
    ReferenceVisibleTransmittance=1.0,
    SourceAvailability24=Enumerable.Repeat(1d,24).ToArray()
};
var daylightUse=use with
{
    OperatingProfile=use.OperatingProfile! with {LightingRuntimeControl=daylightIntent}
};
var daylightClimate=BuildClimate(source,24) with
{
    Samples=BuildClimate(source,24).Samples.Select(x=>x with
    {
        GlobalHorizontalIrradianceWm2=400,
        DirectNormalIrradianceWm2=250,
        DiffuseHorizontalIrradianceWm2=150
    }).ToArray()
};
var daylightResolved=EawResolvedEpbModelMaterializer.Create(construction,daylightClimate,daylightUse,null,null,systems);
Check(daylightResolved.IsResolved,"source qualified daylight model resolves");
var daylightMat=EawIso52016HourlyMaterializer.Materialize(daylightResolved);
Check(daylightMat.IsReady,"daylight input is valid");
var daylightInputs=Enumerable.Range(0,daylightMat.PreparedWeatherSamples.Count).Select(i=>
    new LightingHourInput("Z1","DAYLIGHT-CIRCUIT","MODEL:WP014:EN15193_FD",
        daylightMat.PreparedWeatherSamples[i].Timestamp.ToUniversalTime(),1,500,1,1,1,.5,0,
        20,0,0,.8,.3,.6)).ToArray();
var daylightSchedule=new EawEn15193HourlySource(
    new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",daylightInputs}},"MODEL:WP014:EN15193_DAYLIGHT");
var daylightExecuted=EawIso52016HourlyExecutor.ExecuteWithTrace(daylightMat,"WP014_DAYLIGHT",nativeEn15193Lighting:daylightSchedule);
var daylightReceipts=daylightExecuted.En15193LightingHoursByZoneId!["Z1"];
Check(daylightReceipts.Count==24,"daylight electricity from every accepted hour");
Check(daylightReceipts.Any(x=>x.OperationElectricalEnergyKwh>.25001),"tau-v loss increases accepted lighting electricity");
Check(daylightReceipts.Any(x=>x.MethodId.Contains("ACTUAL_TAUV_STATE",StringComparison.Ordinal)),"daylight provenance reflected in receipts");
foreach(var receiptNow in daylightReceipts)
{
    Near(receiptNow.StandbyElectricalEnergyKwh,.02,1e-12,"daylight standby never modulated");
    Near(receiptNow.TotalElectricalEnergyKwh,receiptNow.OperationElectricalEnergyKwh+.02,1e-12,"daylight receipt electricity single owner");
    Near(receiptNow.ConvectiveHeatGainW+receiptNow.RadiantHeatGainW,
        (receiptNow.OperationElectricalEnergyKwh*.8+receiptNow.StandbyElectricalEnergyKwh*.3)*1000,
        1e-7,"daylight accepted heat/electric conservation");
}
var daylightB=daylightMat.InputsByZoneId["Z1"].Boundary;
var lightLegacy=daylightMat.BaseLightingHeatGainWattsByZoneId["Z1"];
var correctedB=daylightB with
{
    InternalHeatGainsWatts=Enumerable.Range(0,24).Select(i=>
        daylightB.InternalHeatGainsWatts[i]-lightLegacy[i]+daylightReceipts[i].OperationElectricalEnergyKwh*1000*.8).ToArray(),
    AdditionalSystemConvectiveHeatWatts=Enumerable.Repeat(20*.3*.4,24).ToArray(),
    AdditionalSystemRadiantHeatWatts=Enumerable.Repeat(20*.3*.6,24).ToArray()
};
var staticReferenceContext=daylightResolved.OperatingContextByZoneId["Z1"];
var staticReferenceResolved=daylightResolved with
{
    OperatingContextByZoneId=new Dictionary<string,EawResolvedZoneOperatingContext>
    {
        ["Z1"]=staticReferenceContext with
        {
            OperatingProfile=staticReferenceContext.OperatingProfile with {LightingRuntimeControl=null}
        }
    }
};
var correctedMat=daylightMat with
{
    ResolvedModel=staticReferenceResolved,
    InputsByZoneId=new Dictionary<string,Iso52016HourlySolverInput>
    {{"Z1",daylightMat.InputsByZoneId["Z1"] with {Boundary=correctedB}}}
};
var correctedExecuted=EawIso52016HourlyExecutor.ExecuteWithTrace(correctedMat,"WP014_DAYLIGHT_MANUAL");
var dl=daylightExecuted.ThermalBalance.Zones.Single().Hourly!;
var ml=correctedExecuted.ThermalBalance.Zones.Single().Hourly!;
for(var i=0;i<24;i++)
{
    Near(dl.SignedLoadWatts[i],ml.SignedLoadWatts[i],1e-6,"accepted daylight physical load parity "+i);
    Near(dl.MeanRadiantTemperatureCelsius[i],ml.MeanRadiantTemperatureCelsius[i],1e-8,"accepted daylight unchanged MRT method "+i);
}
// All default H5059/EPB calculations remain the electricity post owner:
Check(daylightSchedule.FinalEnergyOwnership==EawEn15193HourlyFlux.NationalOwner,"H5059 ownership preserved");

if(hours==24)
{
// WP014-R1: the SAME native calculate executor uses sourced task-plane lux instead of
// the SIA relative-tau-v correction when the frozen technical-system owner provides
// an explicit ISO 52016-3 desk calibration. This is still a simplified Eq.(2)/(4)
// research path, never an EN15193 Annex F9 normative data source.
var luxModel=new EpbLightingDaylightDeskModel("WIN:O1",115,1.0,0.04,0,"MODEL:WP014R1:DESK");
var fullOnOffSystems=systems with {ByZoneId=new Dictionary<string,EawHourlyZoneSystemOwnership>
{
    ["Z1"]=systems.ByZoneId["Z1"] with
    {
        LightingDimmingAvailable=false,
        LightingDaylightDeskModel=luxModel,
        LightingRatedArtificialIlluminanceLux=600
    }
}};
// A physically meaningful 24-hour fixture has ZERO night-time solar flux.
// The older WP014 synthetic fixture held 400 W/m² even at night; ISO52010 may
// then produce negative incident-plane values, which must not be accepted as lux.
var luxClimate=daylightClimate with {Samples=daylightClimate.Samples.Select(x=>
    x with {GlobalHorizontalIrradianceWm2=x.Timestamp.Hour is >=9 and <=15?900:0,
            DirectNormalIrradianceWm2=0,
            DiffuseHorizontalIrradianceWm2=x.Timestamp.Hour is >=9 and <=15?900:0}).ToArray()};
var luxResolved=EawResolvedEpbModelMaterializer.Create(construction,luxClimate,daylightUse,null,null,fullOnOffSystems);
Check(luxResolved.IsResolved,"R1 closed-loop resolved EPB model");
var luxMaterialized=EawIso52016HourlyMaterializer.Materialize(luxResolved);
Check(luxMaterialized.IsReady,"R1 closed-loop materialized hourly model");
var luxInputs=Enumerable.Range(0,luxMaterialized.PreparedWeatherSamples.Count).Select(i=>
    daylightInputs[i] with {IntervalStartUtc=luxMaterialized.PreparedWeatherSamples[i].Timestamp.ToUniversalTime()}).ToArray();
var luxNative=new EawEn15193HourlySource(new Dictionary<string,IReadOnlyList<LightingHourInput>>
    {{"Z1",luxInputs}},"MODEL:WP014R1:NATIVE");
var fullOnOff=EawIso52016HourlyExecutor.ExecuteWithTrace(luxMaterialized,"WP014R1_BINARY",nativeEn15193Lighting:luxNative);
var allBinary=fullOnOff.En15193LightingHoursByZoneId!["Z1"];
Check(allBinary.Count==24,"R1 24 hour single lighting owner");
var luxEvidence=fullOnOff.LightingDeskHoursByZoneId!["Z1"];
Check(luxEvidence.Count==24&&luxEvidence.All(x=>x is not null),"R1 task-plane lux stored for every accepted hour");
for(var i=0;i<24;i++)
{
    var e=luxEvidence[i]!;
    Check(e.DaylightLux>=0 && e.ArtificialLux>=0 && e.VisibleTransmittance is >=0 and <=1,
        "R1 physically bounded post-shading lux/tau-v");
    Near(e.ElectricalOperationFraction,allBinary[i].OperationElectricalEnergyKwh*1000/500,1e-9,
        "R1 receipt and accepted lux control use same electric state");
}

foreach(var item in allBinary)
{
    var factor=item.OperationElectricalEnergyKwh*1000/(500*1);
    Check(Math.Abs(factor)<1e-11||Math.Abs(factor-1)<1e-11,"R1 nondim physically binary 0/100 power");
    Near(item.StandbyElectricalEnergyKwh,.02,1e-12,"R1 standby independent of daylight");
    Check(item.MethodId.Contains("EAW_ACTUAL_DESK_LUX",StringComparison.Ordinal),"R1 actual lux method provenance");
    Check(item.FactorQualification==EawEn15193HourlyFlux.LuxQualification,"R1 simplified method explicitly non-Annex-F9");
    Near(item.TotalElectricalEnergyKwh,item.OperationElectricalEnergyKwh+item.StandbyElectricalEnergyKwh,1e-12,
        "R1 electric power balance");
}
// The dimming and switching capabilities are source-owned. The same Calculate path
// accepts a manufacturer-sourced non-linear curve without changing the thermal solver.
var luxCurve=new[]{new EpbLightingDimmingPoint(0,0),new EpbLightingDimmingPoint(.5,.6),new EpbLightingDimmingPoint(1,1)};
var dimSystems=fullOnOffSystems with {ByZoneId=new Dictionary<string,EawHourlyZoneSystemOwnership>
    {{"Z1",fullOnOffSystems.ByZoneId["Z1"] with {LightingDimmingAvailable=true,LightingDimmingCurve=luxCurve}}}};
var dimResolved=EawResolvedEpbModelMaterializer.Create(construction,luxClimate,daylightUse,null,null,dimSystems);
var dimMat=EawIso52016HourlyMaterializer.Materialize(dimResolved);
Check(dimMat.IsReady,"R1 dimmable materialization");
var dimExec=EawIso52016HourlyExecutor.ExecuteWithTrace(dimMat,"WP014R1_DIM",nativeEn15193Lighting:luxNative);
var dimReceipts=dimExec.En15193LightingHoursByZoneId!["Z1"];
Check(dimReceipts.Any(x=>x.OperationElectricalEnergyKwh>0.00001 && x.OperationElectricalEnergyKwh<.49999),
    "R1 Calculate yields partial load from calibrated dimming");
Check(dimReceipts.All(x=>x.FactorQualification==EawEn15193HourlyFlux.LuxQualification),
    "R1 no native normative Annex F9 promotion");
// The frozen ownership cannot declare dimming without its manufacturer curve.
var noCurveSystems=fullOnOffSystems with {ByZoneId=new Dictionary<string,EawHourlyZoneSystemOwnership>
    {{"Z1",fullOnOffSystems.ByZoneId["Z1"] with {LightingDimmingAvailable=true}}}};
var noCurveResolved=EawResolvedEpbModelMaterializer.Create(construction,luxClimate,daylightUse,null,null,noCurveSystems);
var noCurveMat=EawIso52016HourlyMaterializer.Materialize(noCurveResolved);
Reject(()=>EawIso52016HourlyExecutor.ExecuteWithTrace(noCurveMat,"WP014R1_UNQUALIFIED",nativeEn15193Lighting:luxNative),
    "R1 dimming true with no photometric curve blocked before invented power");
}
Console.WriteLine($"WP014_NATIVE_LIGHTING_PASS={passes}; hours={hours}; init={init}; electric={executed.En15193AnnualElectricalKwhByZoneId["Z1"]:0.####}kWh");

static BuildingModelSnapshot BuildModel()
{
    var wall=new BoundaryRecord
    {
        BoundaryId="EXT",BuildingId="B",StoreyId="S",ZoneId="Z1",GeometryRevision="G",Role=BoundaryRole.Wall,
        Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,
        GrossAreaM2=20,OpeningAreaM2=2,NetOpaqueAreaM2=18,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3,
        OpeningIds=new[]{"O1"}
    };
    var opening=new OpeningRecord
    {
        OpeningId="O1",SourceOpeningId="O1",SourceAreaM2=2,BuildingId="B",StoreyId="S",ZoneId="Z1",HostBoundaryId="EXT",
        GeometryRevision="OG",AreaM2=2,TiltDegrees=90,AzimuthDegrees=180,Representation=OpeningRepresentationKind.PlanarExact2D
    };
    return new BuildingModelSnapshot
    {
        ModelId="E2_MODEL",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=150,ZoneIds=new[]{"Z1"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"Z1"}}},
        Zones=new[]{new ZoneRecord{ZoneId="Z1",BuildingId="B",StoreyId="S",GeometryRevision="ZG",LevelIndex=0,ComponentIndex=0,VolumeM3=150,FloorAreaM2=50}},
        Boundaries=new[]{wall},Openings=new[]{opening},SurfaceElements=Array.Empty<SurfaceElementRecord>(),Validation=Array.Empty<ValidationMessage>()
    };
}

static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source)
        {DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var opaque=new EpbOpaqueConstruction("C","wall",new IEpbConstructionLayer[]{layer},source);
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,0.33,0.50,2.0,0,2.0);
    var perf=new EpbConstructionThermalPerformance("FIX",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
    var assigned=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",opaque,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    var fperf=new EpbFenestrationThermalPerformance("FIX",EpbFenestrationProductKind.Window,1.2,null,null,1.1,1.3,0.04,null,EpbThermalTransmittanceSourceKind.ProjectOverride,source,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
    var window=new EawAssignedWindowConstruction(EawConstructionRole.Window,"WIN",fperf,0.55,0.65,0.8,"Outdoors",source);
    return ConstructionAssignmentMaterializer.Create(model,new[]{assigned},window);
}

static EawUseContextDefinition BuildUse()
{
    if(!EawHourlyOperatingProfileResolver.TryResolveDefault("WG_1_2",out var op,out var source))throw new InvalidOperationException("No WG_1_2 operating profile.");
    return new EawUseContextDefinition("WG_1_2",20,26,"fixture",Array.Empty<string>(),op,source,false,false);
}

static EpbClimateDataset BuildClimate(EpbSourceReference source,int hours)
{
    var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
    var samples=Enumerable.Range(0,hours).Select(i=>
    {
        var ts=start.AddHours(i);return new EpbWeatherSample(ts,5,0.60,0,0,0,2,DayOfYear:ts.DayOfYear,ClockHour:ts.Hour+1);
    }).ToArray();
    return new EpbClimateDataset($"E2_{hours}","CUSTOM",47,15,350,samples,source,
        new EpbWeatherDatasetMetadata("E2 fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Stage E E2 automatic runtime fixture"));
}
