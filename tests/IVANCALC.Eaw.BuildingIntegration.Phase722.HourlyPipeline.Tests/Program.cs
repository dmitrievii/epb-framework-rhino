using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

var failures = new List<string>();
void Check(bool ok, string name, string detail="")
{
    Console.WriteLine($"{(ok?"PASS":"FAIL")} | {name}{(detail.Length>0?" | "+detail:"")}");
    if(!ok) failures.Add(name+(detail.Length>0?": "+detail:""));
}

var source = new EpbSourceReference("PHASE7_22_NATIVE_FIXTURE", "1", EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture, Note:"Resolved Model + Materializer + Annex-D native regression fixture");
var model = BuildModel();
var construction = BuildConstruction(model, source);
var climate = BuildClimate(source);

// Exercise the public GH authoring bridges, not only the native resolver API.
var useComponent = new UseContextComponent();
var useDa = new GH_TestDataAccess().WithInput(0,"OFFICE");
useComponent.TestSolve(useDa);
Check(useDa.Data.TryGetValue(0,out var authoredUseRaw) && authoredUseRaw is EawUseContextDefinition authoredUse && authoredUse.OperatingProfile?.Id=="office_landscaped",
    "Use Context auto-resolves visible OFFICE to hourly operating profile");
var overrideDa = new GH_TestDataAccess().WithInput(0,"OFFICE").WithInput(1,22.0);
useComponent.TestSolve(overrideDa);
Check(overrideDa.Data.TryGetValue(0,out var overrideRaw) && overrideRaw is EawUseContextDefinition overrideUse && overrideUse.HeatingSetpointIsOverride && Math.Abs(overrideUse.HeatingSetpointCelsius-22.0)<1e-12,
    "Use Context explicit heating override retains precedence");
var systemComponent = new HourlySystemContextComponent();
var systemDa = new GH_TestDataAccess().WithInput(0,model).WithInput(1,"AVAILABLE").WithInput(2,"UNAVAILABLE").WithInput(3,"MECHANICAL_DESIGN_FLOW").WithInput(4,360.0).WithInput(5,0.7).WithInput(6,true);
systemComponent.TestSolve(systemDa);
Check(systemDa.Data.TryGetValue(0,out var authoredSystemsRaw) && authoredSystemsRaw is EawHourlySystemOwnershipSet authoredSystems && authoredSystems.Covers(model.Zones.Select(x=>x.ZoneId).ToHashSet(StringComparer.Ordinal)),
    "System Context creates one explicit owner per stable ZoneId");
Check(authoredSystemsRaw is EawHourlySystemOwnershipSet authoredSystems2 && authoredSystems2.ByZoneId.Values.All(x=>x.MechanicalOutdoorAirflowCubicMetresPerSecond is >0d),
    "System Context allocates explicit mechanical design airflow without setpoint inference");

// Existing EAW/H5056/H5059 system authoring must adapt into the same stable-zone hourly ownership contract.
var eawHeatingGenerator=new EawHeatGeneratorData(
    H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,10.0,false,"HP_FIXTURE",null,null,null,null,null,null,null,
    H5056HeatingDhwPreset.EfhGroundwaterHeatPump,new H5056SystemOverrides(HeatPumpTestCop:3.5),true,"fixture");
var eawHeatingData=new EawHeatingSystemData(
    new[]{new ZoneId("ZA")},null,null,null,eawHeatingGenerator,null,Array.Empty<H5056HeatingDhwDefinition>(),
    H5056HeatingDhwPreset.EfhGroundwaterHeatPump,true,"fixture");
var h5059=new H5059LightingDefinition(
    new ZoneId("ZA"),H5059LightingMethod.FastTrack,1.0,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,
    H5059OccupancyControl.ManualOnAutoOff,H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean,false,9.0,null,"fixture");
var eawVent=new VentilationDefinition(
    new VentilationId("VENT_ZA"),new[]{new ZoneId("ZA")},VentilationMode.Mechanical,0.3,180.0,0.75,
    nightVentilationAvailable:false,summerBypassAvailable:true,EvidenceType.DesignValue);
var existingSystems=new EawBuildingSystems("fixture","fixture",false)
{
    Heating=new[]{new EawHeatingSystem("fixture","fixture",false){Data=eawHeatingData}},
    Lighting=new[]{new EawLightingSystem("fixture","fixture",false){Definition=new EawLightingSystemDefinition(h5059,1.0,"fixture")}},
    Ventilation=new[]{new EawVentilation("fixture","fixture",false){CoreVentilation=eawVent}},
};
var adapterDa=new GH_TestDataAccess().WithInput(0,construction).WithInput(1,climate).WithInput(2,authoredUseRaw!).WithInput(3,existingSystems);
var resolvedComponent=new ResolvedEpbModelComponent();
resolvedComponent.TestSolve(adapterDa);
Check(adapterDa.Data.TryGetValue(0,out var adaptedRaw) && adaptedRaw is EawResolvedEpbModel adapted && adapted.IsResolved,
    "existing EAW systems adapt into Resolved EPB Model");
if(adaptedRaw is EawResolvedEpbModel adaptedModel)
{
    var owner=adaptedModel.SystemOwnership.ByZoneId["ZA"];
    Check(owner.CapacityMode==EawHvacCapacityMode.InstalledCapacity && Math.Abs(owner.MaximumHeatingPowerWatts!.Value-10_000d)<1e-9,
        "H5056 rated heating capacity maps to stable-zone installed capacity");
    Check(owner.HeatingPerformanceKind==EawSystemPerformanceKind.Cop && Math.Abs(owner.HeatingPerformanceCoefficient!.Value-3.5)<1e-12 && owner.HeatingEnergyCarrierId=="ELECTRICITY",
        "H5056 COP and carrier map as downstream performance evidence");
    Check(Math.Abs(owner.LightingSpecificConnectedPowerWattsPerSquareMetre!.Value-9.0)<1e-12,
        "H5059 connected lighting power maps to hourly lighting owner");
    Check(owner.VentilationSupplyControl==EawVentilationSupplyControlMode.HeatRecovery && owner.HeatRecoveryControl==EawHeatRecoveryControlMode.AutoBypass && owner.SummerBypassAvailable,
        "EAW mechanical ventilation maps heat recovery and bypass control explicitly");
    Check(owner.VentilationRuntimeControl==EawVentilationRuntimeControlMode.OccupancyWithMinimum && Math.Abs(owner.MinimumOccupiedMechanicalFlowFraction-0.5)<1e-12 && owner.UnoccupiedMechanicalFlowFraction==0d,
        "EAW mechanical ventilation resolves hourly occupancy runtime and hygienic minimum", $"min={owner.MinimumOccupiedMechanicalFlowFraction:0.###}");
}
EawUseContextDefinition Use(string id,double h,double? c)
{
    if(!EawHourlyOperatingProfileResolver.TryResolveDefault(id,out var op,out var opSource))
        throw new InvalidOperationException($"No fixture operating profile bridge for {id}.");
    return new EawUseContextDefinition(id,h,c,"fixture",Array.Empty<string>(),op,opSource,false,false);
}
var uses = new Dictionary<string,EawUseContextDefinition>(StringComparer.Ordinal)
{
    ["ZA"] = Use("OFFICE",20,26),
    ["ZB"] = Use("EDUCATION",20,26),
};
var systems = new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
{
    ["ZA"] = new("ZA",true,true,true,true,0.025,0.75,false,"fixture",Array.Empty<string>(),
        LightingSpecificConnectedPowerWattsPerSquareMetre:8.0,
        HeatingPerformanceKind:EawSystemPerformanceKind.Cop,HeatingPerformanceCoefficient:3.2,HeatingEnergyCarrierId:"ELECTRICITY",
        CoolingPerformanceKind:EawSystemPerformanceKind.Eer,CoolingPerformanceCoefficient:3.0,CoolingEnergyCarrierId:"ELECTRICITY",
        VentilationSupplyControl:EawVentilationSupplyControlMode.HeatRecovery,HeatRecoveryControl:EawHeatRecoveryControlMode.Always),
    ["ZB"] = new("ZB",true,false,false,false,null,null,false,"fixture",Array.Empty<string>()),
},Array.Empty<string>());
// Stage-C production spine: EPB Model owns model assembly without public Ground Audit/qV,zy,
// then canonical Calculate emits the common typed M2 result consumed by the Thermal Reader.
var stageCModelDa = new GH_TestDataAccess()
    .WithInput(0, model)
    .WithInput(1, construction)
    .WithInput(2, climate)
    .WithInput(3, new object[]
    {
        new EawZoneIndoorConditionsAssignment("ZA", uses["ZA"]),
        new EawZoneIndoorConditionsAssignment("ZB", uses["ZB"]),
    })
    .WithInput(4, systems);
var stageCModelComponent = new EpbModelComponent();
stageCModelComponent.TestSolve(stageCModelDa);
Check(stageCModelDa.Data.TryGetValue(0, out var stageCModelRaw) && stageCModelRaw is EawModelGoo stageCModelGoo && stageCModelGoo.Value.ResolvedEpbModel?.IsResolved == true,
    "Stage-C EPB Model resolves without public Ground Audit/qV,zy");
Check(stageCModelDa.Data.TryGetValue(1, out var stageCStatusRaw) && stageCStatusRaw?.ToString()?.StartsWith("Accepted · HOURLY_EPW", StringComparison.Ordinal) == true,
    "Stage-C EPB Model acceptance status declares the hourly route");
if(stageCModelRaw is EawModelGoo selectorModelGoo)
{
    var availableModels=EawCalculateCompleteComponent.AvailableCalculationModels(selectorModelGoo.Value);
    Check(availableModels.SequenceEqual(new[]{"MONTHLY","ISO52016","ISO13790"}),
        "Calculate exposes MONTHLY plus both hourly models when native hourly climate and all hourly profiles are resolved",string.Join(",",availableModels));
    var unresolvedProfileUses=selectorModelGoo.Value.ResolvedEpbModel!.UseByZoneId.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
    var firstZoneId=unresolvedProfileUses.Keys.OrderBy(x=>x,StringComparer.Ordinal).First();
    unresolvedProfileUses[firstZoneId]=unresolvedProfileUses[firstZoneId] with { OperatingProfile=null, OperatingProfileSource=null };
    var noProfileResolved=selectorModelGoo.Value.ResolvedEpbModel! with { UseByZoneId=unresolvedProfileUses };
    var noProfileModel=selectorModelGoo.Value with { ResolvedEpbModel=noProfileResolved };
    var noProfileModels=EawCalculateCompleteComponent.AvailableCalculationModels(noProfileModel);
    Check(!noProfileModels.Contains("ISO52016") && !noProfileModels.Contains("ISO13790"),
        "Calculate hides hourly models when any zone lacks an hourly operating profile",string.Join(",",noProfileModels));
}
if (stageCModelRaw is EawModelGoo stageCModelGoo2)
{
    Check(stageCModelGoo2.Value.ResolvedEpbModel!.AnnexDInterfaces.All(x => x.AirflowAToBCubicMetresPerSecond == 0d && x.AirflowBToACubicMetresPerSecond == 0d),
        "Stage-C EPB Model invents no interzone airflow");
    var stageCCalcDa = new GH_TestDataAccess().WithInput(0, stageCModelGoo2).WithInput(1, true).WithInput(2, "ISO52016");
    new EawCalculateCompleteComponent().TestSolve(stageCCalcDa);
    Check(stageCCalcDa.Data.TryGetValue(0, out var stageCResultRaw) && stageCResultRaw is EawResultGoo stageCResultGoo && stageCResultGoo.Value.Data?.ThermalBalance is not null,
        "Stage-C Calculate emits typed ThermalBalance inside common Result");
    Check(stageCResultRaw is EawResultGoo stageCResultGoo2 && stageCResultGoo2.Value.Data?.ThermalSummary is not null && stageCResultGoo2.Value.Data.SourceClosure.Status == "M2CalculatedOnly",
        "Stage-C Calculate emits ThermalSummary and explicit M2-only closure");
    var externalSelection = EawSolarIrradiationSelection.External(ConstantExternalField(stageCModelGoo2.Value.ResolvedEpbModel!, 123.0));
    var stageCExternalDa = new GH_TestDataAccess().WithInput(0, stageCModelGoo2).WithInput(1, true).WithInput(2, "ISO52016").WithInput(5, externalSelection);
    new EawCalculateCompleteComponent().TestSolve(stageCExternalDa);
    Check(stageCExternalDa.Data.TryGetValue(0, out var externalResultRaw) && externalResultRaw is EawResultGoo externalResultGoo && externalResultGoo.Value.Data?.ThermalBalance is not null,
        "Canonical Calculate accepts typed External Raytracing solar selection");
    Check(externalResultRaw is EawResultGoo externalResultGoo2 && externalResultGoo2.Value.Data!.Diagnostics.Any(x=>x.Message.Contains("EXTERNAL_RAYTRACING",StringComparison.Ordinal)),
        "Canonical Calculate reports External Raytracing solar ownership");
    if (stageCResultRaw is EawResultGoo stageCResultGoo3)
    {
        var stageCReaderDa = new GH_TestDataAccess().WithInput(0, stageCResultGoo3).WithInput(1, "Building").WithInput(3, "HeatingLoad").WithInput(4,"MONTHLY").WithInput(5,"SUM");
        new ThermalBalanceResultsComponent().TestSolve(stageCReaderDa);
        Check(stageCReaderDa.Data.ContainsKey(0) && stageCReaderDa.Data.ContainsKey(1),
            "Thermal Balance Reader consumes canonical Calculate Result directly");
    }
}

var airflow = new[]{new EawInterzoneAirflowDefinition("ZA","ZB",0.02,source)};
var resolved = EawResolvedEpbModelMaterializer.Create(construction, climate, uses, null, airflow, systems);
Check(resolved.IsResolved, "resolved model succeeds", string.Join(";",resolved.Diagnostics));
Check(resolved.UseByZoneId["ZA"].ProfileId=="OFFICE" && resolved.UseByZoneId["ZB"].ProfileId=="EDUCATION", "stable mixed-use ownership");
Check(resolved.SystemOwnership.ByZoneId["ZA"].MechanicalVentilationInstalled && !resolved.SystemOwnership.ByZoneId["ZB"].MechanicalVentilationInstalled, "stable per-zone System ownership");
Check(resolved.OperatingContextByZoneId.Count==2, "one resolved operating context per ZoneId");
Check(resolved.AnnexDInterfaces.Count==1, "one physical Annex-D interface");
var iface=resolved.AnnexDInterfaces.Single();
Check(Math.Abs(iface.TransmissionHeatTransferCoefficientWattsPerKelvin-6.0)<1e-9, "mirrored Htr not double counted", iface.TransmissionHeatTransferCoefficientWattsPerKelvin.ToString("G17"));
Check(iface.BoundaryConditionMode=="PreviousHourAdjacentSurfaceNode", "previous-hour adjacent surface semantic");
Check(iface.AirflowAToBCubicMetresPerSecond==0.02 && iface.AirflowBToACubicMetresPerSecond==0, "one-way airflow ownership");
Check(iface.VentilationHeatTransferCoefficientAToBWattsPerKelvin>0, "Annex-D Hve resolved");
Check(resolved.AnnexDHourlyExecutionOrder.SequenceEqual(new[]{"ZA","ZB"}), "D.2 source before receiver", string.Join("->",resolved.AnnexDHourlyExecutionOrder));

var mat=EawIso52016HourlyMaterializer.Materialize(resolved);
Check(mat.IsReady, "hourly materializer ready", string.Join(";",mat.Diagnostics));
Check(mat.InputsByZoneId.Count==2, "one hourly input per stable ZoneId");
Check(mat.InputsByZoneId["ZA"].Elements.Any(x=>x.Kind==Iso52016ElementKind.OpaqueInterzone), "ZA interzone element materialized");
Check(mat.InputsByZoneId["ZB"].Elements.Any(x=>x.Kind==Iso52016ElementKind.OpaqueInterzone), "ZB interzone element materialized");
Check(!mat.Diagnostics.Any(x=>x.StartsWith("HOURLY_USE_PATTERN_CONSTANTIZED",StringComparison.Ordinal)), "constantized Use fallback removed from normal path");
Check(mat.OperatingStatesByZoneId.Count==2 && mat.OperatingStatesByZoneId.Values.All(x=>x.Count==24), "24 M1-6 operating states per zone");
Check(mat.OperatingStatesByZoneId["ZA"].Select(x=>x.OccupancyFactor).Distinct().Count()>1, "Office occupancy schedule varies hourly");
Check(mat.InputsByZoneId["ZA"].Boundary.InternalHeatGainsWatts.Distinct().Count()>1, "Office sensible gains vary hourly");
Check(mat.InputsByZoneId["ZA"].Boundary.HeatingSetpointCelsius.Min()<mat.InputsByZoneId["ZA"].Boundary.HeatingSetpointCelsius.Max(), "Office operative heating criterion follows occupied/unoccupied schedule");
Check(mat.InputsByZoneId["ZA"].Boundary.VentilationHeatTransferCoefficientWattsPerKelvin.Distinct().Count()>1, "mechanical design airflow is hourly runtime-scheduled rather than constant 24/7");
Check(mat.ScheduledVentilationAirflowCubicMetresPerSecondByZoneId["ZA"].Min()<1e-12 && mat.ScheduledVentilationAirflowCubicMetresPerSecondByZoneId["ZA"].Max()>0d, "mechanical ventilation switches off in unoccupied schedule states and runs when occupied");
Check(mat.InputsByZoneId["ZB"].Boundary.VentilationHeatTransferCoefficientWattsPerKelvin.Distinct().Count()>1, "EN16798 requirement fallback is occupancy-gated and hourly");
Check(mat.Diagnostics.Any(x=>x.StartsWith("HOURLY_AIRFLOW_SYSTEM:ZA",StringComparison.Ordinal)), "mechanical airflow provenance visible");
Check(mat.Diagnostics.Any(x=>x.StartsWith("HOURLY_AIRFLOW_FALLBACK:ZB",StringComparison.Ordinal)), "requirement-as-actual fallback provenance visible");
Check(mat.Diagnostics.Any(x=>x.StartsWith("HOURLY_HEAT_RECOVERY_EXECUTOR_CONTROL:ZA",StringComparison.Ordinal)), "heat-recovery controller is delegated to previous-hour executor");
Check(mat.Diagnostics.Any(x=>x.StartsWith("HOURLY_LIGHTING_POWER_SYSTEM:ZA",StringComparison.Ordinal)), "connected lighting power ownership is visible");
Check(mat.Diagnostics.Any(x=>x.StartsWith("HOURLY_HEATING_PERFORMANCE_EVIDENCE:ZA:Cop",StringComparison.Ordinal)), "heating COP/carrier evidence is preserved without dividing zone load");

// Pre-SurfaceElement fixtures remain valid only on the internal ISO 52010 route; external raytracing must fail closed.
var legacyModel=BuildModel();
legacyModel.SurfaceElements=Array.Empty<SurfaceElementRecord>();
var legacyConstruction=BuildConstruction(legacyModel,source);
var legacyResolved=EawResolvedEpbModelMaterializer.Create(legacyConstruction,climate,uses,null,airflow,systems);
var legacyMat=EawIso52016HourlyMaterializer.Materialize(legacyResolved);
Check(legacyMat.IsReady && legacyMat.Diagnostics.Any(x=>x.StartsWith("HOURLY_LEGACY_BOUNDARY_SOLAR_FALLBACK:",StringComparison.Ordinal)), "legacy BoundaryRecord fallback remains available for ISO 52010");
bool legacyExternalRejected=false;
try { EawIso52016HourlyMaterializer.Materialize(legacyResolved,new EawIncidentSolarField(EawSolarIrradianceMethod.ExternalRaytracing,legacyResolved.ModelId,"TEST_GEOMETRY",EawExternalSolarIrradianceImporter.ClimateFingerprint(legacyResolved.Climate),legacyResolved.Climate.Samples.Count,1.0,new Dictionary<string,EawIncidentSolarElementSeries>(StringComparer.Ordinal){["LEGACY_FAKE"]=new("LEGACY_FAKE",20,Enumerable.Repeat(123.0,legacyResolved.Climate.Samples.Count).ToArray())},true,Array.Empty<string>())); }
catch(InvalidOperationException ex) { legacyExternalRejected=ex.Message.Contains("requires stable exterior SurfaceElementIds",StringComparison.Ordinal); }
Check(legacyExternalRejected,"legacy topology is rejected by External Raytracing fail-closed gate");

var externalField=ConstantExternalField(resolved,123.0);
var externalMat=EawIso52016HourlyMaterializer.Materialize(resolved,externalField);
Check(externalMat.IsReady && ReferenceEquals(externalMat.IncidentSolarField,externalField), "external incident field reaches hourly materializer");
Check(externalMat.Diagnostics.Any(x=>x.StartsWith("HOURLY_SOLAR_SOURCE:EXTERNAL_RAYTRACING",StringComparison.Ordinal)), "external solar provenance visible");
var externalElement=externalMat.InputsByZoneId.Values.SelectMany(x=>x.Elements).First(x=>x.Kind is Iso52016ElementKind.OpaqueExterior or Iso52016ElementKind.TransparentExterior);
var externalInput=externalMat.InputsByZoneId.Values.First(x=>x.Elements.Any(e=>ReferenceEquals(e,externalElement) || e.ElementId==externalElement.ElementId));
Check(externalElement.SolarOrientationId.StartsWith("EXT:",StringComparison.Ordinal), "external solar is keyed by SurfaceElementId rather than orientation", externalElement.SolarOrientationId);
Check(Math.Abs(externalInput.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[externalElement.SolarOrientationId][0]-123.0)<1e-12,
    "per-surface external irradiance is passed unchanged to ISO 52016", externalElement.SolarOrientationId);
Check(externalMat.Diagnostics.Any(x=>x.StartsWith("HOURLY_FIXED_SHADING_OWNERSHIP:EXTERNAL_RAYTRACING_GEOMETRY",StringComparison.Ordinal)),
    "fixed geometric shading is not multiplied a second time");

// Physical Overhang must reach the internal ISO52010→ISO52016 hourly solar path, not only Rhino preview/B8110 factors.
var shadeModel=BuildShadingModel();
var shadeBaseConstruction=BuildShadingConstruction(shadeModel,source);
var shadeClimate=BuildSunnyClimate(source);
var shadeUse=new Dictionary<string,EawUseContextDefinition>(StringComparer.Ordinal){{"ZA",uses["ZA"]}};
var shadeSystemSet=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){{"ZA",systems.ByZoneId["ZA"]}},Array.Empty<string>());
var shadeBaseResolved=EawResolvedEpbModelMaterializer.Create(shadeBaseConstruction,shadeClimate,shadeUse,null,null,shadeSystemSet);
var overhangOverride=new EawWindowEnvelopeOverride("O-SHADE",FixedShadingFactorHeating:0.75,FixedShadingFactorCooling:0.55,Source:"HOURLY_OVERHANG_FIXTURE")
{
    FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("OH1","Overhang","CENTER",1.20,0.10,0,0,null,null,"PROJECT_PHYSICAL_GEOMETRY")}
};
var shadeConstruction=shadeBaseConstruction with { WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal){{"O-SHADE",overhangOverride}} };
var shadeResolved=EawResolvedEpbModelMaterializer.Create(shadeConstruction,shadeClimate,shadeUse,null,null,shadeSystemSet);
var unshadedMat=EawIso52016HourlyMaterializer.Materialize(shadeBaseResolved);
var shadedMat=EawIso52016HourlyMaterializer.Materialize(shadeResolved);
var unshadedWindow=unshadedMat.InputsByZoneId["ZA"].Elements.Single(x=>x.Kind==Iso52016ElementKind.TransparentExterior);
var shadedWindow=shadedMat.InputsByZoneId["ZA"].Elements.Single(x=>x.Kind==Iso52016ElementKind.TransparentExterior);
var unshadedIrr=unshadedMat.InputsByZoneId["ZA"].Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[unshadedWindow.SolarOrientationId].Sum();
var shadedIrr=shadedMat.InputsByZoneId["ZA"].Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[shadedWindow.SolarOrientationId].Sum();
Check(shadedWindow.SolarOrientationId.StartsWith("WINSH:",StringComparison.Ordinal)&&shadedIrr<unshadedIrr-1e-6,
    "physical Overhang reduces internal hourly incident solar before ISO52016",$"unshaded={unshadedIrr:0.###}; shaded={shadedIrr:0.###}");
var unshadedSolar=EawIso52016HourlyExecutor.Execute(unshadedMat).Zones.Single().Hourly!.SolarGainWatts.Sum();
var shadedSolar=EawIso52016HourlyExecutor.Execute(shadedMat).Zones.Single().Hourly!.SolarGainWatts.Sum();
Check(shadedSolar<unshadedSolar-1e-6,"physical Overhang changes hourly thermal result",$"solar gains {unshadedSolar:0.###} -> {shadedSolar:0.###} Wh-step");

// Hotfix6 regression: finite parametric extensions are calculation geometry, not preview-only metadata.
// A wider overhang must mask more direct beam for oblique sun, and side-fin top/bottom extensions
// must change the finite projected shadow on the same opening.
var overhangNarrow=new EawWindowEnvelopeOverride("O-SHADE",Source:"HOTFIX6_OVERHANG_NARROW")
{
    FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("OH-NARROW","Overhang","CENTER",1.20,0.10,0,0,null,null,"PROJECT_PHYSICAL_GEOMETRY")}
};
var overhangWide=new EawWindowEnvelopeOverride("O-SHADE",Source:"HOTFIX6_OVERHANG_WIDE")
{
    FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("OH-WIDE","Overhang","CENTER",1.20,0.10,1.50,1.50,null,null,"PROJECT_PHYSICAL_GEOMETRY")}
};
EawIso52016HourlyMaterialization ShadeMat(EawWindowEnvelopeOverride ov)
{
    var c=shadeBaseConstruction with { WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal){{"O-SHADE",ov}} };
    return EawIso52016HourlyMaterializer.Materialize(EawResolvedEpbModelMaterializer.Create(c,shadeClimate,shadeUse,null,null,shadeSystemSet));
}
double WindowIrradiance(EawIso52016HourlyMaterialization m)
{
    var w=m.InputsByZoneId["ZA"].Elements.Single(x=>x.Kind==Iso52016ElementKind.TransparentExterior);
    return m.InputsByZoneId["ZA"].Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[w.SolarOrientationId].Sum();
}
var narrowOhIrr=WindowIrradiance(ShadeMat(overhangNarrow));
var wideOhIrr=WindowIrradiance(ShadeMat(overhangWide));
Check(wideOhIrr<narrowOhIrr-1e-6,"Overhang Left/Right Extension changes hourly shading",$"irradiance {narrowOhIrr:0.###} -> {wideOhIrr:0.###}");

var finShort=new EawWindowEnvelopeOverride("O-SHADE",Source:"HOTFIX6_FIN_SHORT")
{
    FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("FIN-SHORT","SideFin","LEFT+RIGHT",1.20,0.05,0,0,null,null,"PROJECT_PHYSICAL_GEOMETRY")}
};
var finExtended=new EawWindowEnvelopeOverride("O-SHADE",Source:"HOTFIX6_FIN_EXTENDED")
{
    FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("FIN-EXT","SideFin","LEFT+RIGHT",1.20,0.05,1.50,1.50,null,null,"PROJECT_PHYSICAL_GEOMETRY")}
};
var shortFinIrr=WindowIrradiance(ShadeMat(finShort));
var extendedFinIrr=WindowIrradiance(ShadeMat(finExtended));
Check(extendedFinIrr<shortFinIrr-1e-6,"Side Fin Top/Bottom Extension changes hourly shading",$"irradiance {shortFinIrr:0.###} -> {extendedFinIrr:0.###}");

// Hotfix6 regression: Side is calculation geometry. LEFT and RIGHT must not collapse to the same
// hourly mask when the sun is off the facade normal. Compare the full hourly irradiance vectors rather
// than only the daily sum, because a symmetric day can legitimately produce similar aggregate totals.
var finLeft=new EawWindowEnvelopeOverride("O-SHADE",Source:"HOTFIX6_FIN_LEFT")
{
    FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("FIN-LEFT","SideFin","LEFT",1.20,0.05,0.50,0.50,null,null,"PROJECT_PHYSICAL_GEOMETRY")}
};
var finRight=new EawWindowEnvelopeOverride("O-SHADE",Source:"HOTFIX6_FIN_RIGHT")
{
    FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("FIN-RIGHT","SideFin","RIGHT",1.20,0.05,0.50,0.50,null,null,"PROJECT_PHYSICAL_GEOMETRY")}
};
IReadOnlyList<double> WindowIrradianceSeries(EawIso52016HourlyMaterialization m)
{
    var w=m.InputsByZoneId["ZA"].Elements.Single(x=>x.Kind==Iso52016ElementKind.TransparentExterior);
    return m.InputsByZoneId["ZA"].Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[w.SolarOrientationId];
}
var leftFinSeries=WindowIrradianceSeries(ShadeMat(finLeft));
var rightFinSeries=WindowIrradianceSeries(ShadeMat(finRight));
var sideMaxDelta=leftFinSeries.Zip(rightFinSeries,(l,r)=>Math.Abs(l-r)).Max();
Check(sideMaxDelta>1e-6,"Side Fin LEFT/RIGHT changes hourly shading profile",$"max hourly irradiance delta={sideMaxDelta:0.###} W/m2");

// Hotfix10 regression: ordinary Solar Protection keeps the base ISO52016 window OPEN but now owns
// a small direct-hourly controller using ISO 52016-3 reference irradiance hysteresis. Explicit Stage-E
// remains the higher-priority advanced owner.
var positionalCompatibility=new EawWindowEnvelopeOverride("COMPAT",null,null,null,null,"AUTOMATIC","CUSTOM",7,"HOTFIX9_POSITIONAL_API");
Check(positionalCompatibility.Priority==7&&positionalCompatibility.Source=="HOTFIX9_POSITIONAL_API"&&positionalCompatibility.SolarProtectionHourlyControl=="OFF",
    "Hotfix10 preserves Hotfix9 positional Window Override constructor semantics while appending hourly control");
var protectedWindowOverride=new EawWindowEnvelopeOverride("O-SHADE",ActivatedSolarEnergyTransmittance:0.20,
    SolarProtectionControl:"AUTOMATIC",SolarProtectionType:"CUSTOM",SolarProtectionHourlyControl:EawSimpleSolarProtectionReferenceControl.Irradiance,Source:"HOTFIX10_SIMPLE_HOURLY_SOLAR_PROTECTION_FIXTURE");
var protectedConstruction=shadeBaseConstruction with
{
    WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal){{"O-SHADE",protectedWindowOverride}}
};
var protectedResolved=EawResolvedEpbModelMaterializer.Create(protectedConstruction,shadeClimate,shadeUse,null,null,shadeSystemSet);
var protectedMat=EawIso52016HourlyMaterializer.Materialize(protectedResolved);
var protectedWindow=protectedMat.InputsByZoneId["ZA"].Elements.Single(x=>x.Kind==Iso52016ElementKind.TransparentExterior);
var baseWindowG=protectedResolved.ConstructionContext.ResolveWindow("O-SHADE").SolarEnergyTransmittance;
Check(Math.Abs(protectedWindow.TotalSolarEnergyTransmittance-baseWindowG)<1e-12 && protectedWindow.Source?.Note?.Contains("HOURLY_BASE_STATE=OPEN",StringComparison.Ordinal)==true,
    "ordinary Solar Protection keeps ISO52016 base window OPEN",$"base g={baseWindowG:R}; active gTot=0.20");
Check(protectedMat.Diagnostics.Any(x=>x.Contains("HOURLY_SIMPLE_SOLAR_PROTECTION_AVAILABLE:O-SHADE",StringComparison.Ordinal)),
    "hourly materialization exposes direct Solar Protection owner");
Check(Math.Abs(EawSimpleSolarProtectionReferenceControl.Radiation10KluxWattsPerSquareMetre-86.95652173913044)<1e-9 &&
      Math.Abs(EawSimpleSolarProtectionReferenceControl.Radiation15KluxWattsPerSquareMetre-130.43478260869566)<1e-9,
    "direct hourly Solar Protection uses ISO reference 10/15 klux thresholds",$"RL={EawSimpleSolarProtectionReferenceControl.Radiation10KluxWattsPerSquareMetre:R}; RH={EawSimpleSolarProtectionReferenceControl.Radiation15KluxWattsPerSquareMetre:R}");
var unprotectedHourly=EawIso52016HourlyExecutor.Execute(unshadedMat).Zones.Single().Hourly!;
var protectedResult=EawIso52016HourlyExecutor.Execute(protectedMat);
var protectedHourly=protectedResult.Zones.Single().Hourly!;
Check(protectedHourly.SolarGainWatts.Sum()<unprotectedHourly.SolarGainWatts.Sum()-1e-6,
    "direct irradiance Solar Protection changes hourly solar gains",$"solar {unprotectedHourly.SolarGainWatts.Sum():0.###} -> {protectedHourly.SolarGainWatts.Sum():0.###}");
var unprotectedCooling=unprotectedHourly.SignedLoadWatts.Where(x=>x<0).Sum(x=>-x);
var protectedCooling=protectedHourly.SignedLoadWatts.Where(x=>x<0).Sum(x=>-x);
Check(Math.Abs(protectedCooling-unprotectedCooling)>1e-6,
    "direct irradiance Solar Protection changes hourly thermal load",$"cooling {unprotectedCooling:0.###} -> {protectedCooling:0.###} Wh-step");
Check(protectedResult.Diagnostics.Any(x=>x.StartsWith("HOURLY_SIMPLE_SOLAR_PROTECTION_EXECUTED:ZA:O-SHADE",StringComparison.Ordinal)),
    "direct hourly Solar Protection execution is auditable");

// Temperature-banded mode is also executable without Stage-E and retains the ISO-derived 22/24 °C bands.
var tempProtectedOverride=protectedWindowOverride with{SolarProtectionHourlyControl=EawSimpleSolarProtectionReferenceControl.IrradianceTemperature,Source="HOTFIX10_SIMPLE_HOURLY_SOLAR_PROTECTION_TINT"};
var tempConstruction=shadeBaseConstruction with{WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal){{"O-SHADE",tempProtectedOverride}}};
var tempResolved=EawResolvedEpbModelMaterializer.Create(tempConstruction,shadeClimate,shadeUse,null,null,shadeSystemSet);
var tempResult=EawIso52016HourlyExecutor.Execute(EawIso52016HourlyMaterializer.Materialize(tempResolved));
Check(tempResult.Diagnostics.Any(x=>x.Contains("mode=ISO_REFERENCE_IRRADIANCE_TEMPERATURE",StringComparison.Ordinal)&&x.Contains("22<=T<24",StringComparison.Ordinal)&&x.Contains("T>=24",StringComparison.Ordinal)),
    "temperature-banded direct Solar Protection exposes 22/24 C + ISO irradiance hysteresis");

// Repair6 regression: ISO13790 must execute the same ordinary Solar Protection owner. Before Repair6
// the legacy 5R1C path always used the base glazing g-value and therefore ignored Solar Protection.
var iso13790Unprotected=Iso13790LegacyRuntime.Execute(unshadedMat);
var iso13790Protected=Iso13790LegacyRuntime.Execute(protectedMat);
var iso13790UnprotectedHourly=iso13790Unprotected.Zones.Single().Hourly!;
var iso13790ProtectedHourly=iso13790Protected.Zones.Single().Hourly!;
Check(iso13790ProtectedHourly.SolarGainWatts.Sum()<iso13790UnprotectedHourly.SolarGainWatts.Sum()-1e-6,
    "ISO13790 ordinary Solar Protection reduces hourly solar gains",
    $"solar {iso13790UnprotectedHourly.SolarGainWatts.Sum():0.###} -> {iso13790ProtectedHourly.SolarGainWatts.Sum():0.###}");
Check(iso13790Protected.Diagnostics.Any(x=>x.StartsWith("ISO13790_SIMPLE_SOLAR_PROTECTION:ZA:",StringComparison.Ordinal)),
    "ISO13790 Solar Protection execution is auditable");

var result=EawIso52016HourlyExecutor.Execute(mat);
result.Validate();
Check(result.Method==EpbThermalBalanceMethod.Hourly, "hourly result method");
Check(result.Zones.Count==2, "two zone results");
Check(result.Zones.All(z=>z.Hourly is not null && z.Hourly.AnnualHours==24), "24 reporting hours per zone");
Check(result.Zones.All(z=>z.Hourly!.SignedLoadWatts.Count==24 && z.Hourly.MonthIndexOneBased?.Count==24), "hourly vectors and month index align");
Check(result.Diagnostics.Any(x=>x.Contains("previous-hour adjacent inside-surface",StringComparison.OrdinalIgnoreCase)), "result provenance exposes Annex-D execution semantic");
var hrAlwaysDiag=result.Diagnostics.FirstOrDefault(x=>x.StartsWith("HOURLY_HEAT_RECOVERY_EXECUTED:ZA:",StringComparison.Ordinal))??string.Empty;
Check(hrAlwaysDiag.Contains("control=Always",StringComparison.Ordinal) && !hrAlwaysDiag.Contains("active-hours=0;",StringComparison.Ordinal) && !hrAlwaysDiag.Contains("active-hours=24;",StringComparison.Ordinal), "heat recovery ALWAYS follows mechanical runtime instead of operating during fan-off hours",hrAlwaysDiag);
Check(result.Diagnostics.Any(x=>x.StartsWith("HOURLY_VENTILATION_RUNTIME_EXECUTED:ZA:",StringComparison.Ordinal)), "hourly ventilation executor exposes runtime diagnostics");

// An explicit RLT operating profile controls ventilation only; gains/setpoints remain on the zone Indoor Conditions profile.
var rltOverrideOwners=new Dictionary<string,EawHourlyZoneSystemOwnership>(systems.ByZoneId,StringComparer.Ordinal)
{
    ["ZA"]=systems.ByZoneId["ZA"] with { VentilationOperatingProfileId="school_classroom" }
};
var rltOverrideResolved=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,airflow,new EawHourlySystemOwnershipSet(rltOverrideOwners,Array.Empty<string>()));
var rltOverrideMat=EawIso52016HourlyMaterializer.Materialize(rltOverrideResolved);
Check(!rltOverrideMat.VentilationOperatingStatesByZoneId["ZA"].Select(x=>x.OccupancyFactor).SequenceEqual(rltOverrideMat.OperatingStatesByZoneId["ZA"].Select(x=>x.OccupancyFactor)), "explicit RLT operating profile overrides ventilation schedule only");
Check(rltOverrideMat.Diagnostics.Any(x=>x.StartsWith("HOURLY_VENTILATION_OPERATING_PROFILE_OVERRIDE:ZA:school_classroom",StringComparison.Ordinal)), "RLT ventilation schedule override provenance visible");

// Night ventilation uses an explicit EAW free-cooling controller and never invents operation merely from availability.
var nightSystem=systems.ByZoneId["ZA"] with
{
    NightVentilationAvailable=true, NightVentilationAirflowCubicMetresPerSecond=0.02, NightVentilationHoursPerDay=8,
    NightVentilationControl=EawNightVentilationControlMode.FreeCooling
};
var nightState=mat.VentilationOperatingStatesByZoneId["ZA"][0] with { OccupancyFactor=0d, SourceHour1To24=1 };
var nightOn=EawHourlyVentilationRuntimeController.ResolveDynamic(nightSystem,nightState,100d,19d,25d,18d,24d);
Check(nightOn.NightVentilationActive && Math.Abs(nightOn.OutdoorAirflowCubicMetresPerSecond-0.02)<1e-12, "night ventilation activates in allocated night window under free-cooling conditions");
var nightCold=EawHourlyVentilationRuntimeController.ResolveDynamic(nightSystem,nightState,100d,10d,25d,18d,24d);
Check(!nightCold.NightVentilationActive, "night ventilation thermal guard prevents winter overcooling");
var nightDayState=nightState with { SourceHour1To24=12 };
Check(!EawHourlyVentilationRuntimeController.ResolveDynamic(nightSystem,nightDayState,100d,19d,25d,18d,24d).NightVentilationActive, "night ventilation is restricted to the allocated overnight schedule");

var sharedAutoBypassSystem=nightSystem with
{
    MechanicalVentilationInstalled=true,
    VentilationSupplyControl=EawVentilationSupplyControlMode.HeatRecovery,
    HeatRecoveryControl=EawHeatRecoveryControlMode.AutoBypass,
    SensibleHeatRecoveryEfficiency=0.75,
};
var sharedBypass=EawHourlyVentilationRuntimeController.ResolveSupplyTemperature(sharedAutoBypassSystem,19d,25d,18d,24d,0.02);
Check(sharedBypass.HeatRecoveryBypassed && !sharedBypass.HeatRecoveryActive && Math.Abs(sharedBypass.SupplyAirTemperatureCelsius-19d)<1e-12,
    "shared supply controller bypasses heat recovery under free-cooling conditions");
var sharedRecovery=EawHourlyVentilationRuntimeController.ResolveSupplyTemperature(sharedAutoBypassSystem,10d,20d,18d,24d,0.02);
Check(sharedRecovery.HeatRecoveryActive && !sharedRecovery.HeatRecoveryBypassed && Math.Abs(sharedRecovery.SupplyAirTemperatureCelsius-17.5d)<1e-12,
    "shared supply controller retains heat recovery outside free-cooling conditions");

// Compare physical ventilation supply strategies on the same zone/time basis.
EawHourlySystemOwnershipSet VariantSystems(EawVentilationSupplyControlMode supplyMode,EawHeatRecoveryControlMode hrMode=EawHeatRecoveryControlMode.Off,double? fixedSupply=null,EawHvacCapacityMode capacityMode=EawHvacCapacityMode.IdealLoadNeeds,double? maxHeating=null)
{
    var za=systems.ByZoneId["ZA"] with
    {
        VentilationSupplyControl=supplyMode, HeatRecoveryControl=hrMode, FixedSupplyAirTemperatureCelsius=fixedSupply,
        CapacityMode=capacityMode, MaximumHeatingPowerWatts=maxHeating, MaximumCoolingPowerWatts=capacityMode==EawHvacCapacityMode.InstalledCapacity?0d:null,
    };
    return new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
    {
        ["ZA"]=za,["ZB"]=systems.ByZoneId["ZB"]
    },Array.Empty<string>());
}
var outdoorResolved=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,airflow,VariantSystems(EawVentilationSupplyControlMode.OutdoorAir));
var outdoorResult=EawIso52016HourlyExecutor.Execute(EawIso52016HourlyMaterializer.Materialize(outdoorResolved));
Check(result.Zones.Single(z=>z.ZoneId=="ZA").AnnualHeatingNeedKilowattHours < outdoorResult.Zones.Single(z=>z.ZoneId=="ZA").AnnualHeatingNeedKilowattHours,
    "sensible heat recovery reduces ZA winter heating need versus outdoor-air supply");

var fixedResolved=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,airflow,VariantSystems(EawVentilationSupplyControlMode.FixedSupplyTemperature,fixedSupply:18.0));
var fixedMat=EawIso52016HourlyMaterializer.Materialize(fixedResolved);
var fixedResult=EawIso52016HourlyExecutor.Execute(fixedMat);
Check(fixedMat.InputsByZoneId["ZA"].Boundary.SupplyAirTemperatureCelsius.All(x=>Math.Abs(x-18.0)<1e-12), "fixed supply temperature materializes explicitly");
Check(fixedResult.Diagnostics.Any(x=>x.StartsWith("HOURLY_FIXED_SUPPLY_EXECUTED:ZA",StringComparison.Ordinal)), "fixed supply controller executes explicitly");

var limitedResolved=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,airflow,VariantSystems(EawVentilationSupplyControlMode.OutdoorAir,capacityMode:EawHvacCapacityMode.InstalledCapacity,maxHeating:1.0));
var limitedMat=EawIso52016HourlyMaterializer.Materialize(limitedResolved);
var limitedResult=EawIso52016HourlyExecutor.Execute(limitedMat);
var limitedZa=limitedResult.Zones.Single(z=>z.ZoneId=="ZA");
Check(Math.Abs(limitedMat.InputsByZoneId["ZA"].Zone.MaximumHeatingPowerWatts-1.0)<1e-12, "installed heating capacity maps to ISO 52016 zone limit");
Check(limitedZa.Hourly!.SignedLoadWatts.Where(x=>x>0).DefaultIfEmpty(0).Max()<=1.0+1e-9, "installed heating capacity caps delivered zone heating power");
Check(limitedZa.Hourly.OperativeTemperatureCelsius.Zip(limitedMat.InputsByZoneId["ZA"].Boundary.HeatingSetpointCelsius,(t,sp)=>sp-t).Max()>0.1, "insufficient installed capacity permits temperature drift below criterion");

// WP-23 R7G R1: actual zone-side caps are independent for heating/cooling,
// and zero equipment availability must produce a fully free-running zone.
var r7gUnavailableOwner=systems.ByZoneId["ZA"] with {CoolingSystemInstalled=false};
var r7gAccepted=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
{
    ["ZA"]=r7gUnavailableOwner,
    ["ZB"]=systems.ByZoneId["ZB"],
},Array.Empty<string>());
var r7gCaps=new Dictionary<string,EawZoneHvacLimit>(StringComparer.Ordinal)
{
    ["ZA"]=new("ZA",0.1d,0.1d,"TEST_EMITTER_W","TEST_INACTIVE_COOLING"),
    ["ZB"]=new("ZB",0.1d,null,"TEST_EMITTER_W","NOT_INSTALLED"),
};
var r7gPolicy=new EawZoneAssignmentPlan("R7G test","r7g-test",false)
{
    LegacyActualHourlyRequested=true,ZoneHvacLimits=r7gCaps,
};
var r7gOldFlag=EawActualHvacCapacityBridge.Apply(r7gAccepted,
    r7gPolicy with {LegacyActualHourlyRequested=false},model);
Check(r7gOldFlag.ByZoneId["ZA"].MaximumHeatingPowerWatts==0.1d &&
      r7gOldFlag.ByZoneId["ZA"].MaximumCoolingPowerWatts==0d,
      "R7G R3 deprecated ideal/actual flag no longer changes zone-side heating or cooling");
var r7gActualOwners=EawActualHvacCapacityBridge.Apply(r7gAccepted,r7gPolicy,model);
Check(r7gActualOwners.ByZoneId["ZA"].CapacityMode==EawHvacCapacityMode.InstalledCapacity &&
      Math.Abs(r7gActualOwners.ByZoneId["ZA"].MaximumHeatingPowerWatts!.Value-0.1d)<1e-12 &&
      r7gActualOwners.ByZoneId["ZA"].MaximumCoolingPowerWatts==0d,
      "R7G separately resolves 0.1 W heating and zero cooling when not installed");
var r7gResolved=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,airflow,r7gActualOwners);
var r7gMat=EawIso52016HourlyMaterializer.Materialize(r7gResolved);
Check(r7gMat.InputsByZoneId["ZA"].Zone.MaximumCoolingPowerWatts==0d &&
      Math.Abs(r7gMat.InputsByZoneId["ZA"].Zone.MaximumHeatingPowerWatts-0.1d)<1e-12,
      "R7G actual thermal capacity limits reach authoritative ISO 52016 zone matrix");
var r7gThermal=EawIso52016HourlyExecutor.Execute(r7gMat);
var r7gZa=r7gThermal.Zones.Single(z=>z.ZoneId=="ZA");
Check(r7gZa.Hourly!.SignedLoadWatts.Where(x=>x>0d).DefaultIfEmpty(0d).Max()<=0.1d+1e-8 &&
      r7gZa.Hourly.SignedLoadWatts.Where(x=>x<0d).DefaultIfEmpty(0d).Min()>=-1e-9,
      "R7G 0.1 W heating and NOT_INSTALLED cooling constrain delivered thermal power");
var r7gNoHvac=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
{
    ["ZA"]=r7gUnavailableOwner with {HeatingSystemInstalled=false},
    ["ZB"]=systems.ByZoneId["ZB"] with {HeatingSystemInstalled=false},
},Array.Empty<string>());
var r7gFreeOwners=EawActualHvacCapacityBridge.Apply(r7gNoHvac,r7gPolicy,model);
var r7gFreeMat=EawIso52016HourlyMaterializer.Materialize(EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,airflow,r7gFreeOwners));
Check(r7gFreeMat.InputsByZoneId.Values.All(x=>x.Zone.MaximumHeatingPowerWatts==0d&&x.Zone.MaximumCoolingPowerWatts==0d),
      "R7G free-running model has zero available heating/cooling for every zone");
var r7gFreeResult=EawIso52016HourlyExecutor.Execute(r7gFreeMat);
Check(r7gFreeResult.Zones.All(z=>z.Hourly!.SignedLoadWatts.All(w=>Math.Abs(w)<=1e-8)),
      "R7G full free-running hourly trajectories have zero mechanical H/C delivered");
var unspecified=r7gPolicy with {ZoneHvacLimits=new Dictionary<string,EawZoneHvacLimit>(StringComparer.Ordinal)
{
    ["ZA"]=new("ZA",null,null,"UNSPECIFIED_NUMERICAL_CEILING","NOT_INSTALLED") { HeatingInstalled=true, CoolingInstalled=false },
    ["ZB"]=r7gCaps["ZB"],
}};
var unspecifiedOwners=EawActualHvacCapacityBridge.Apply(r7gAccepted,unspecified,model);
Check(unspecifiedOwners.ByZoneId["ZA"].MaximumHeatingPowerWatts==EawHvacCapacityLimits.UnspecifiedInstalledWatts &&
      unspecifiedOwners.ByZoneId["ZA"].MaximumCoolingPowerWatts==0d,
      "R7G R3 unspecified installed heating uses 1 MW numerical ceiling; cooling off remains zero");
var coolingWithoutRating=unspecified with {ZoneHvacLimits=new Dictionary<string,EawZoneHvacLimit>(StringComparer.Ordinal)
{
    ["ZA"]=new("ZA",null,null,"NOT_INSTALLED","UNSPECIFIED_NUMERICAL_CEILING") { HeatingInstalled=false, CoolingInstalled=true },
    ["ZB"]=r7gCaps["ZB"],
}};
var coolingWithoutRatingOwner=EawActualHvacCapacityBridge.Apply(r7gAccepted,coolingWithoutRating,model).ByZoneId["ZA"];
Check(coolingWithoutRatingOwner.MaximumCoolingPowerWatts==1_000_000d &&
      coolingWithoutRatingOwner.MaximumHeatingPowerWatts==0d && coolingWithoutRatingOwner.CoolingSystemInstalled,
      "R7G R3 installed Cooling without rated power runs at 1 MW instead of EAW-R7G-CAPACITY-UNRESOLVED");
var staleTyped=r7gAccepted.ByZoneId["ZA"] with { HeatingSystemInstalled=true, CoolingSystemInstalled=true, MaximumHeatingPowerWatts=0.01d, MaximumCoolingPowerWatts=0.01d };
var conflictingTyped=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
{
    ["ZA"]=staleTyped,
    ["ZB"]=r7gAccepted.ByZoneId["ZB"],
},Array.Empty<string>());
var canonicalPlan=r7gPolicy with {ZoneHvacLimits=new Dictionary<string,EawZoneHvacLimit>(StringComparer.Ordinal)
{
    ["ZA"]=new("ZA",3d,null,"ZONE_MANAGER_EMITTER_CEILING","NOT_INSTALLED") { HeatingInstalled=true, CoolingInstalled=false },
    ["ZB"]=r7gCaps["ZB"],
}};
var authoritative=EawActualHvacCapacityBridge.Apply(conflictingTyped,canonicalPlan,model).ByZoneId["ZA"];
Check(authoritative.MaximumHeatingPowerWatts==3d && authoritative.MaximumCoolingPowerWatts==0d &&
      authoritative.HeatingSystemInstalled && !authoritative.CoolingSystemInstalled,
      "R7G R3 single Zone Manager emitter cap owns exactly 3 W, not a duplicate typed-generator minimum; Not installed wins stale typed owner");
Check(EawHvacCapacityLimits.Resolve(true,0d,"ZA","Heating")==0d &&
      EawHvacCapacityLimits.Resolve(true,0.1d,"ZA","Heating")==0.1d,
      "R7H1 zero zone emitter capacity is accepted without changing plant identity");
Check(EawHvacCapacityLimits.Resolve(true,null,"ZA","Heating")==1_000_000d &&
      EawHvacCapacityLimits.Resolve(false,null,"ZA","Cooling")==0d,
      "R7G R3 one backend capacity resolver handles unlimited and off");

// AUTO_BYPASS is an explicit EAW free-cooling controller, not a normative ISO default.
var summerClimate=BuildConstantClimate(source,19.5);
var summerUses=uses.ToDictionary(kv=>kv.Key,kv=>kv.Value with
{
    HeatingSetpointCelsius=18.0,CoolingSetpointCelsius=20.0,HeatingSetpointIsOverride=true,CoolingSetpointIsOverride=true
},StringComparer.Ordinal);
var autoOwners=new Dictionary<string,EawHourlyZoneSystemOwnership>(systems.ByZoneId,StringComparer.Ordinal)
{
    ["ZA"]=systems.ByZoneId["ZA"] with
    {
        LightingSpecificConnectedPowerWattsPerSquareMetre=50.0,SummerBypassAvailable=true,
        VentilationSupplyControl=EawVentilationSupplyControlMode.HeatRecovery,HeatRecoveryControl=EawHeatRecoveryControlMode.AutoBypass
    }
};
var autoSystems=new EawHourlySystemOwnershipSet(autoOwners,Array.Empty<string>());
var autoResolved=EawResolvedEpbModelMaterializer.Create(construction,summerClimate,summerUses,null,airflow,autoSystems);
var autoResult=EawIso52016HourlyExecutor.Execute(EawIso52016HourlyMaterializer.Materialize(autoResolved));
var autoDiag=autoResult.Diagnostics.FirstOrDefault(x=>x.StartsWith("HOURLY_HEAT_RECOVERY_EXECUTED:ZA:",StringComparison.Ordinal))??string.Empty;
Check(autoDiag.Contains("control=AutoBypass",StringComparison.Ordinal) && !autoDiag.Contains("bypass-hours=0;",StringComparison.Ordinal),
    "AUTO_BYPASS opens only under explicit free-cooling conditions",autoDiag);

// ISO 13790 compatibility uses the same dynamic ventilation/free-cooling ownership rather than the
// scheduled/base Hve vector. A single-zone fixture avoids unsupported Annex-D/ground reductions.
var legacySingleModel=BuildLegacySingleZoneModel();
var legacySingleConstruction=BuildConstruction(legacySingleModel,source);
var legacySingleClimate=BuildConstantClimate(source,19.5);
var legacySingleUse=Use("OFFICE",18,20) with { HeatingSetpointIsOverride=true, CoolingSetpointIsOverride=true };
var legacySingleSystem=new EawHourlyZoneSystemOwnership(
    "ZA",true,true,true,true,0.005,0.75,true,"fixture",Array.Empty<string>(),
    LightingSpecificConnectedPowerWattsPerSquareMetre:80.0,
    VentilationSupplyControl:EawVentilationSupplyControlMode.HeatRecovery,HeatRecoveryControl:EawHeatRecoveryControlMode.AutoBypass,
    VentilationRuntimeControl:EawVentilationRuntimeControlMode.Constant,
    NightVentilationAvailable:true,NightVentilationAirflowCubicMetresPerSecond:0.05,NightVentilationHoursPerDay:8,
    NightVentilationControl:EawNightVentilationControlMode.FreeCooling);
var legacySingleResolved=EawResolvedEpbModelMaterializer.Create(legacySingleConstruction,legacySingleClimate,
    new Dictionary<string,EawUseContextDefinition>(StringComparer.Ordinal){{"ZA",legacySingleUse}},null,null,
    new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal){{"ZA",legacySingleSystem}},Array.Empty<string>()));
var legacySingleMaterialized=EawIso52016HourlyMaterializer.Materialize(legacySingleResolved);
var legacy13790=Iso13790LegacyRuntime.Execute(legacySingleMaterialized);
var legacyVentDiag=legacy13790.Diagnostics.FirstOrDefault(x=>x.StartsWith("ISO13790_VENTILATION_RUNTIME:ZA:",StringComparison.Ordinal))??string.Empty;
Check(legacy13790.Method==EpbThermalBalanceMethod.Legacy5R1C && legacyVentDiag.Contains("night-free-cooling-hours=",StringComparison.Ordinal) && !legacyVentDiag.Contains("night-free-cooling-hours=0;",StringComparison.Ordinal),
    "ISO13790 hourly route executes dynamic night/free-cooling ventilation",legacyVentDiag);
Check(!legacyVentDiag.Contains("bypass-hours=0;",StringComparison.Ordinal),
    "ISO13790 hourly route executes shared AUTO_BYPASS supply control",legacyVentDiag);

// V3.1 regression: source-side category + zone + step admission prevents a large
// 60-zone run from retaining or instantiating unrequested ventilation records.
var oneZoneVentilation=new EawHourlyTraceSettings
{
    Mode=EawHourlyTraceMode.Custom,
    StorageMode=EawHourlyTraceStorageMode.StreamToDisk,
    CustomCategories=new[]{"ventilation"},ZoneIds=new[]{"ZA"},
    StartStep=0,EndStep=23,
    OutputDirectory=Path.Combine(Path.GetTempPath(),"IVANCALC_Eaw","v31-trace-scoping",Guid.NewGuid().ToString("N"))
};
using(var scoped=EawHourlyTraceSession.Start(oneZoneVentilation,24))
{
    Check(scoped is not null,"V3.1 custom one-zone ventilation trace starts on disk");
    if(scoped is not null)
    {
        Check(scoped.ShouldCaptureZone("ZA",3) && !scoped.ShouldCaptureZone("ZB",3) && !scoped.ShouldCaptureZone("ZA",24),
            "V3.1 rejects other zones and out-of-range steps before constructing records");
        Check(scoped.Includes("ventilation","actual_m3s",3,"ZA") && !scoped.Includes("thermal","air_c",3,"ZA")
              && !scoped.Includes("ventilation","actual_m3s",3,"ZB"),
            "V3.1 ventilation-only, one-zone category filter");
        var t=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero);
        scoped.Record(3,t,"ventilation","actual_m3s",EawHourlyTraceScope.Zone,"ZA","",0.125,"m3/s");
        scoped.Record(3,t,"ventilation","actual_m3s",EawHourlyTraceScope.Zone,"ZB","",0.250,"m3/s");
        scoped.Record(3,t,"thermal","air_c",EawHourlyTraceScope.Zone,"ZA","",21.0,"degC");
        scoped.Record(24,t,"ventilation","actual_m3s",EawHourlyTraceScope.Zone,"ZA","",0.375,"m3/s");
        var trace=scoped.FinalizeTrace(0,24);
        var actual=EawHourlyTraceReader.Read(trace,new EawHourlyTraceQuery{}).Records;
        Check(actual.Count==1 && actual[0].ZoneId=="ZA" && actual[0].Category=="ventilation"
            && actual[0].Quantity=="actual_m3s" && actual[0].NumericValue==0.125,
            "V3.1 disk trace contains only the selected zone/signal/time without synthetic data");
    }
}

// Alpha40 validation instrumentation must validate ISO 13790 itself, not only the ISO 52016 route.
var traceRoot=Path.Combine(Path.GetTempPath(),"IVANCALC_Eaw","alpha40-regression",Guid.NewGuid().ToString("N"));
var fullTraceSettings=new EawHourlyTraceSettings
{
    Mode=EawHourlyTraceMode.FullValidation,StorageMode=EawHourlyTraceStorageMode.Memory,OutputDirectory=traceRoot,
    Release=BuildingEnergyCalculationCoordinator.HourlyTraceRelease,TemporalBasis=EawValidationTraceTemporalBasis.LegacyIso13790Hourly,
    CalculationMethod="ISO13790_ANNEX_C_5R1C",MethodOwner="ISO 13790:2008 Annex C legacy validation fixture",
};
var legacyTraceExecution=Iso13790LegacyRuntime.ExecuteWithTrace(legacySingleMaterialized,fullTraceSettings);
Check(legacyTraceExecution.TraceHandle is { TemporalBasis:EawValidationTraceTemporalBasis.LegacyIso13790Hourly },
    "alpha40 produces an ISO13790 validation-trace handle");
if(legacyTraceExecution.TraceHandle is { } legacyTrace)
{
    var airResidual=EawHourlyTraceReader.Read(legacyTrace,new EawHourlyTraceQuery{Quantity="balance.iso13790_air_residual_w",ZoneId="ZA"}).Records;
    var surfaceResidual=EawHourlyTraceReader.Read(legacyTrace,new EawHourlyTraceQuery{Quantity="balance.iso13790_surface_residual_w",ZoneId="ZA"}).Records;
    var massResidual=EawHourlyTraceReader.Read(legacyTrace,new EawHourlyTraceQuery{Quantity="balance.iso13790_mass_residual_w",ZoneId="ZA"}).Records;
    Check(airResidual.Count==24 && airResidual.All(x=>Math.Abs(x.NumericValue??double.NaN)<1e-7),
        "ISO13790 trace exposes exact air-node equation residual",$"max={airResidual.Select(x=>Math.Abs(x.NumericValue??double.NaN)).DefaultIfEmpty().Max():G6}");
    Check(surfaceResidual.Count==24 && surfaceResidual.All(x=>Math.Abs(x.NumericValue??double.NaN)<1e-7),
        "ISO13790 trace exposes exact surface-node equation residual");
    Check(massResidual.Count==24 && massResidual.All(x=>Math.Abs(x.NumericValue??double.NaN)<1e-7),
        "ISO13790 trace exposes exact mass-node equation residual");
    Check(legacyTrace.AvailableQuantities.Contains("legacy13790.phi_mtot_w",StringComparer.Ordinal) &&
          legacyTrace.AvailableQuantities.Contains("legacy13790.h_tr3_wk",StringComparer.Ordinal) &&
          legacyTrace.AvailableQuantities.Contains("legacy13790.unrestricted_load_w",StringComparer.Ordinal),
        "ISO13790 trace retains 5R1C equation intermediates and unrestricted load");
}

var thermalComponent=new EpbThermalBalanceComponent();
Check(thermalComponent.Params.Input[0].Name=="Resolved EPB Model", "Thermal Balance normal input is Resolved EPB Model");
var thermalDa=new GH_TestDataAccess().WithInput(0,resolved).WithInput(1,"ISO52016").WithInput(2,"HOURLY").WithInput(5,true);
thermalComponent.TestSolve(thermalDa);
Check(thermalDa.Data.TryGetValue(0,out var ghRaw) && ghRaw is EpbThermalBalanceResult ghResult && ghResult.Zones.Count==2, "GH Thermal Balance executes reconstructed Resolved EPB Model");
Check(thermalDa.Data.TryGetValue(1,out var ghStatus) && string.Equals(ghStatus?.ToString(),"Calculated",StringComparison.Ordinal), "GH Thermal Balance status Calculated");

// SIA2024 hourly ownership must not be forced through an invented B8110/H505x use mapping.
var siaRoom=Sia2024UserCodeProfileLibrary.Resolve("SIA2024:1.01");
var siaScenario=siaRoom.Resolve(Sia2024Scenario.Standard);
var siaOp=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(siaRoom,Sia2024Scenario.Standard);
var siaUse=new EawUseContextDefinition(siaRoom.Id,siaScenario.HeatingSetpointC,siaScenario.CoolingSetpointC,
    "SIA2024_USER_CODE_PROFILE_LIBRARY",Array.Empty<string>(),siaOp,"SIA2024_TEST",false,false){Profile=null};
var siaUses=model.Zones.Select(z=>new EawZoneIndoorConditionsAssignment(z.ZoneId,siaUse)).ToArray();
var siaSelections=new EawSystemsSelectionSet(
    new("Heating",EawSubsystemAuthoringMode.PresetReference,"DIRECT_ELECTRIC",null,null,"TEST"),
    new("Cooling",EawSubsystemAuthoringMode.PresetReference,"AIR_COOLED_ROOM_COMPRESSION",null,null,"TEST"),
    new("Ventilation",EawSubsystemAuthoringMode.PresetReference,"MECHANICAL_AIR_RENEWAL",null,null,"TEST"),
    new("DHW",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"TEST"));
var siaBuildingSystems=new EawBuildingSystems("SIA Stage-D selection fixture",EawFingerprint.Of(siaSelections),false){TechnicalSystemSelections=siaSelections};
var siaModelDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,construction).WithInput(2,climate).WithInput(3,siaUses).WithInput(4,siaBuildingSystems);
var siaModelComponent=new EpbModelComponent();
siaModelComponent.TestSolve(siaModelDa);
Check(siaModelDa.Data.TryGetValue(0,out var siaModelRaw)&&siaModelRaw is EawModelGoo siaModelGoo&&siaModelGoo.Value.ResolvedEpbModel?.IsResolved==true,
    "SIA2024:1.01 resolves as hourly M2 ownership without a B8110 profile",
    siaModelDa.Data.TryGetValue(2,out var siaDiagRaw)?siaDiagRaw?.ToString()??string.Empty:string.Empty);
if(siaModelRaw is EawModelGoo siaResolvedGoo)
{
    var siaResolvedModel=siaResolvedGoo.Value;
    var available=EawCalculateCompleteComponent.AvailableCalculationModels(siaResolvedModel);
    Check(available.SequenceEqual(new[]{"MONTHLY","ISO52016","ISO13790"}),"SIA+EPW exposes MONTHLY and hourly calculation models",string.Join(",",available));
    if(siaResolvedModel.ResolvedEpbModel is null) { Check(false,"SIA resolved payload exists"); }
    else {
    var siaOwner=siaResolvedModel.ResolvedEpbModel.SystemOwnership.ByZoneId["ZA"];
    Check(!siaOwner.MechanicalVentilationInstalled && siaOwner.MechanicalOutdoorAirflowCubicMetresPerSecond is null &&
          siaOwner.Diagnostics.Any(x=>x.StartsWith("NONAT_VENTILATION_UNRESOLVED_ZERO:",StringComparison.Ordinal)),
        "SIA2024:1.01 unresolved ventilation is explicit zero/not-invented rather than a calculation blocker");
    var siaHourly=BuildingEnergyCalculationCoordinator.Execute(siaResolvedModel);
    Check(siaHourly.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed&&siaHourly.Result.Data?.ThermalBalance?.Method==EpbThermalBalanceMethod.Hourly,
        "SIA+EPW ISO52016 completes without mandatory AT H505x bridge",siaHourly.Diagnostics.Summary);
    Check(siaHourly.Diagnostics.Entries.Any(x=>x.Code=="EAW-STAGEH-NONAT-100")&&!siaHourly.Diagnostics.HasErrors,
        "SIA hourly result explicitly skips AT H505x as not applicable rather than FAILED");
    var siaTraceSettings=new EawHourlyTraceSettings
    {
        Mode=EawHourlyTraceMode.FullValidation,StorageMode=EawHourlyTraceStorageMode.Memory,
        OutputDirectory=Path.Combine(traceRoot,"sia-monthly")
    };
    var siaMonthly=BuildingEnergyCalculationCoordinator.ExecuteHourlyAggregatedMonthly(siaResolvedModel,null,siaTraceSettings);
    Check(siaMonthly.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed&&siaMonthly.Result.Data?.ThermalBalance?.Method==EpbThermalBalanceMethod.Monthly,
        "SIA+EPW MONTHLY executes ISO52016 hourly then calendar-month aggregation",siaMonthly.Diagnostics.Summary);
    Check(siaMonthly.Result.Data?.ThermalBalance?.Zones.All(z=>z.Hourly is null)==true,
        "SIA MONTHLY projection hides hourly vectors and exposes monthly thermal result");
    Check(siaMonthly.HourlyTrace is { TemporalBasis:EawValidationTraceTemporalBasis.HourlyWithMonthlyProjection },
        "SIA MONTHLY trace declares hourly ISO52016 + monthly reporting projection rather than synthetic native monthly physics");
    if(siaMonthly.HourlyTrace is { } siaTrace)
    {
        var monthlyNeed=EawHourlyTraceReader.Read(siaTrace,new EawHourlyTraceQuery{Quantity="monthly.heating_need_kwh",ZoneId="ZA"}).Records;
        Check(monthlyNeed.Count==12 && monthlyNeed.All(x=>x.PeriodLabel.StartsWith("Month ",StringComparison.Ordinal)),
            "hourly-to-monthly trace appends 12 labelled monthly reporting periods",$"count={monthlyNeed.Count}");
        var export1=EawHourlyTraceExporter.Export(siaTrace,Path.Combine(traceRoot,"sia-a"));
        var export2=EawHourlyTraceExporter.Export(siaTrace,Path.Combine(traceRoot,"sia-b"));
        var h1=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(export1)));
        var h2=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(export2)));
        Check(string.Equals(h1,h2,StringComparison.Ordinal),"validation-trace ZIP export is deterministic",h1);
    }
    var siaCanonicalHourlyDa=new GH_TestDataAccess().WithInput(0,siaResolvedGoo).WithInput(1,true).WithInput(2,"ISO52016");
    new EawCalculateCompleteComponent().TestSolve(siaCanonicalHourlyDa);
    Check(siaCanonicalHourlyDa.Data.TryGetValue(0,out var siaCanonicalHourlyRaw)&&siaCanonicalHourlyRaw is EawResultGoo siaCanonicalHourlyGoo&&
          siaCanonicalHourlyGoo.Value.Data?.ThermalBalance?.Method==EpbThermalBalanceMethod.Hourly&&
          !siaCanonicalHourlyGoo.Value.Data.Diagnostics.Any(x=>x.Code=="EAW-GH-CALC-ADAPTIVE-UNSUPPORTED"),
        "Canonical Calculate executes SIA+EPW ISO52016 without false adaptive failure");
    var siaCanonicalMonthlyDa=new GH_TestDataAccess().WithInput(0,siaResolvedGoo).WithInput(1,true).WithInput(2,"MONTHLY");
    new EawCalculateCompleteComponent().TestSolve(siaCanonicalMonthlyDa);
    Check(siaCanonicalMonthlyDa.Data.TryGetValue(0,out var siaCanonicalMonthlyRaw)&&siaCanonicalMonthlyRaw is EawResultGoo siaCanonicalMonthlyGoo&&
          siaCanonicalMonthlyGoo.Value.Data?.ThermalBalance?.Method==EpbThermalBalanceMethod.Monthly&&
          !siaCanonicalMonthlyGoo.Value.Data.Diagnostics.Any(x=>x.Code=="EAW-GH-CALC-ADAPTIVE-UNSUPPORTED"),
        "Canonical Calculate executes SIA+EPW MONTHLY projection without false adaptive failure");
    }
}

// A SIA profile that actually supplies an area-normalized ventilation requirement must materialize it as design airflow.
var siaOfficeRoom=Sia2024UserCodeProfileLibrary.Resolve("SIA2024:12.01");
var siaOfficeScenario=siaOfficeRoom.Resolve(Sia2024Scenario.Standard);
var siaOfficeOp=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(siaOfficeRoom,Sia2024Scenario.Standard);
var siaOfficeUse=new EawUseContextDefinition(siaOfficeRoom.Id,siaOfficeScenario.HeatingSetpointC,siaOfficeScenario.CoolingSetpointC,
    "SIA2024_USER_CODE_PROFILE_LIBRARY",Array.Empty<string>(),siaOfficeOp,"SIA2024_TEST",false,false){Profile=null};
var siaOfficeUses=model.Zones.Select(z=>new EawZoneIndoorConditionsAssignment(z.ZoneId,siaOfficeUse)).ToArray();
var siaOfficeDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,construction).WithInput(2,climate).WithInput(3,siaOfficeUses).WithInput(4,siaBuildingSystems);
new EpbModelComponent().TestSolve(siaOfficeDa);
if(siaOfficeDa.Data.TryGetValue(0,out var siaOfficeRaw)&&siaOfficeRaw is EawModelGoo siaOfficeGoo&&siaOfficeGoo.Value.ResolvedEpbModel is { } siaOfficeResolved)
{
    var officeOwner=siaOfficeResolved.SystemOwnership.ByZoneId["ZA"];
    var officeExpectedQv=siaOfficeOp.VentilationRequirementReference!.KnownComponentTotalLpsM2*model.Zones.Single(z=>z.ZoneId=="ZA").FloorAreaM2/1000d;
    Check(officeOwner.MechanicalVentilationInstalled && officeOwner.MechanicalOutdoorAirflowCubicMetresPerSecond is { } oqv && Math.Abs(oqv-officeExpectedQv)<1e-12,
        "SIA area-normalized ventilation requirement materializes to mechanical design airflow",$"qv={officeOwner.MechanicalOutdoorAirflowCubicMetresPerSecond:0.#####}; expected={officeExpectedQv:0.#####}");
}
else Check(false,"SIA office model resolves for ventilation ownership");

// User-facing SIA selectors expose the full library. Every Standard scenario must survive the same
// Stage-C → ISO52016 and Stage-C → monthly-projection paths, not only the default residential row.
var siaProfileFailures=new List<string>();
foreach(var profile in Sia2024UserCodeProfileLibrary.Profiles)
foreach(var siaScenarioMode in new[]{Sia2024Scenario.Existing,Sia2024Scenario.Standard,Sia2024Scenario.Target})
{
    try
    {
        var scenarioRow=profile.Resolve(siaScenarioMode);
        var op=Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(profile,siaScenarioMode);
        var use=new EawUseContextDefinition(profile.Id,scenarioRow.HeatingSetpointC,scenarioRow.CoolingSetpointC,
            "SIA2024_USER_CODE_PROFILE_LIBRARY",Array.Empty<string>(),op,$"SIA2024_ALL_PROFILE_REGRESSION:{siaScenarioMode}",false,false){Profile=null};
        var assignments=model.Zones.Select(z=>new EawZoneIndoorConditionsAssignment(z.ZoneId,use)).ToArray();
        var da=new GH_TestDataAccess().WithInput(0,model).WithInput(1,construction).WithInput(2,climate).WithInput(3,assignments).WithInput(4,siaBuildingSystems);
        new EpbModelComponent().TestSolve(da);
        if(!da.Data.TryGetValue(0,out var raw)||raw is not EawModelGoo goo||goo.Value.ResolvedEpbModel?.IsResolved!=true)
        { siaProfileFailures.Add($"{profile.Id}/{siaScenarioMode}: model unresolved"); continue; }
        var hourly=BuildingEnergyCalculationCoordinator.Execute(goo.Value);
        if(hourly.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed)
        { siaProfileFailures.Add($"{profile.Id}/{siaScenarioMode}: hourly: "+string.Join(" | ",hourly.Diagnostics.Entries.Where(x=>string.Equals(x.Severity,"Error",StringComparison.OrdinalIgnoreCase)).Select(x=>x.Message))); continue; }
        var monthly=BuildingEnergyCalculationCoordinator.ExecuteHourlyAggregatedMonthly(goo.Value);
        if(monthly.Status!=IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed)
            siaProfileFailures.Add($"{profile.Id}/{siaScenarioMode}: monthly: "+string.Join(" | ",monthly.Diagnostics.Entries.Where(x=>string.Equals(x.Severity,"Error",StringComparison.OrdinalIgnoreCase)).Select(x=>x.Message)));
    }
    catch(Exception ex){siaProfileFailures.Add($"{profile.Id}/{siaScenarioMode}: {ex.GetType().Name}: {ex.Message}");}
}
Check(siaProfileFailures.Count==0,"all SIA2024 profiles/scenarios execute through hourly and monthly-projection Calculate",string.Join(" || ",siaProfileFailures));

// Hotfix4 regression: Construction Assignment may legitimately lag one BuildingCreator recompute while
// ModelId remains stable. The canonical EPB Model must bind construction properties to the current geometry
// snapshot before hourly ground materialization; otherwise ISO52016/ISO13790 can see a stale snapshot with
// no GroundContactRegions and fail even though the current Building Model already contains the analytical
// ISO 13370 region.
var currentGroundModel=BuildGroundModel(includeGroundRegion:true);
var staleGroundModel=BuildGroundModel(includeGroundRegion:false); // same ModelId, older snapshot
var staleGroundConstruction=BuildGroundConstruction(staleGroundModel,source);
var groundUse=Use("OFFICE",20,26);
var groundSystems=new EawHourlySystemOwnershipSet(new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal)
{
    ["ZG"]=new("ZG",true,true,false,true,0.01,null,false,"fixture",Array.Empty<string>(),VentilationRuntimeControl:EawVentilationRuntimeControlMode.Constant),
},Array.Empty<string>());
var groundModelDa=new GH_TestDataAccess()
    .WithInput(0,currentGroundModel)
    .WithInput(1,staleGroundConstruction)
    .WithInput(2,BuildFullYearClimate(source))
    .WithInput(3,new object[]{groundUse})
    .WithInput(4,groundSystems);
new EpbModelComponent().TestSolve(groundModelDa);
Check(groundModelDa.Data.TryGetValue(0,out var groundRaw) && groundRaw is EawModelGoo groundGoo &&
      ReferenceEquals(groundGoo.Value.ResolvedEpbModel?.BuildingModel,currentGroundModel),
    "EPB Model rebinds stale Construction Assignment to current Building Model snapshot");
Check(groundRaw is EawModelGoo groundGoo2 && groundGoo2.Value.ResolvedEpbModel?.GroundContext?.IsReady==true,
    "current analytical GroundContactRegion auto-materializes Ground Audit without public input");
if(groundRaw is EawModelGoo groundCalcGoo)
{
    var groundIso52016=BuildingEnergyCalculationCoordinator.Execute(groundCalcGoo.Value);
    Check(groundIso52016.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,
        "ISO52016 completes with automatic Ground Audit after current-model rebind",groundIso52016.Diagnostics.Summary);
    var groundIso13790=BuildingEnergyCalculationCoordinator.ExecuteLegacyIso13790(groundCalcGoo.Value);
    Check(groundIso13790.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,
        "ISO13790 completes with automatic Ground Audit after current-model rebind",groundIso13790.Diagnostics.Summary);
}
else Check(false,"ground-current EPB Model is available for hourly calculations");

// Hotfix5 regression: some BuildingCreator/serialized snapshots preserve the exact analytical
// GroundFloorExternalWall junction but omit the redundant GroundContactRegions list. HOURLY_EPW
// must recover the ISO13370 region from that geometry truth instead of failing with
// GROUND_ANALYTICAL_REGION_MISSING or requiring a public Ground Audit component.
var recoverableGroundModel=BuildGroundModel(includeGroundRegion:false,includeGroundJunction:true);
var recoverableGroundConstruction=BuildGroundConstruction(recoverableGroundModel,source);
var recoverGroundDa=new GH_TestDataAccess()
    .WithInput(0,recoverableGroundModel)
    .WithInput(1,recoverableGroundConstruction)
    .WithInput(2,BuildFullYearClimate(source))
    .WithInput(3,new object[]{groundUse})
    .WithInput(4,groundSystems);
new EpbModelComponent().TestSolve(recoverGroundDa);
Check(recoverGroundDa.Data.TryGetValue(0,out var recoverGroundRaw) && recoverGroundRaw is EawModelGoo recoverGroundGoo &&
      recoverGroundGoo.Value.ResolvedEpbModel?.BuildingModel.GroundContactRegions.Count==1 &&
      recoverGroundGoo.Value.ResolvedEpbModel.GroundContext?.IsReady==true,
    "HOURLY_EPW recovers missing GroundContactRegion from analytical GroundFloorExternalWall junction");
if(recoverGroundRaw is EawModelGoo recoverGroundCalcGoo)
{
    Check(recoverGroundCalcGoo.Value.ResolvedEpbModel?.Diagnostics.Any(x=>x.StartsWith("GROUND_CONTEXT=RECOVERED_FROM_ANALYTICAL_GROUND_FLOOR_JUNCTIONS",StringComparison.Ordinal))==true,
        "recovered EPW ground provenance is explicit");
    var recoveredIso52016=BuildingEnergyCalculationCoordinator.Execute(recoverGroundCalcGoo.Value);
    Check(recoveredIso52016.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,
        "ISO52016 completes after analytical ground-region recovery",recoveredIso52016.Diagnostics.Summary);
    var recoveredIso13790=BuildingEnergyCalculationCoordinator.ExecuteLegacyIso13790(recoverGroundCalcGoo.Value);
    Check(recoveredIso13790.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,
        "ISO13790 completes after analytical ground-region recovery",recoveredIso13790.Diagnostics.Summary);
}
else Check(false,"recoverable-ground EPB Model is available for hourly calculations");


// Hotfix6 portable compatibility: older snapshots can retain the exact ground-floor junction but
// attach it to a wall boundary id. Zone ownership is still analytical truth and must recover the
// same ground region without a rectangular/perimeter guess.
var zoneOwnedGroundModel=BuildGroundModel(includeGroundRegion:false,includeGroundJunction:true,junctionReferencesGroundBoundary:false);
var zoneOwnedGroundConstruction=BuildGroundConstruction(zoneOwnedGroundModel,source);
var zoneOwnedGroundResolved=EawResolvedEpbModelMaterializer.Create(zoneOwnedGroundConstruction,BuildFullYearClimate(source),
    new Dictionary<string,EawUseContextDefinition>(StringComparer.Ordinal){{"ZG",groundUse}},null,null,groundSystems);
Check(zoneOwnedGroundResolved.BuildingModel.GroundContactRegions.Count==1 && zoneOwnedGroundResolved.GroundContext?.IsReady==true,
    "ground recovery accepts zone-owned GroundFloorExternalWall analytical junction when legacy boundary id differs");
Check(zoneOwnedGroundResolved.Diagnostics.Any(x=>x.StartsWith("GROUND_REGION_RECOVERY_COMPAT:",StringComparison.Ordinal)),
    "legacy zone-owned ground-junction recovery exposes explicit compatibility provenance");

// Full 8760-hour ownership gate: short fixtures can hide calendar/profile indexing defects.
var fullYearClimate=BuildFullYearClimate(source);
var fullYearDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,construction).WithInput(2,fullYearClimate).WithInput(3,siaUses).WithInput(4,siaBuildingSystems);
new EpbModelComponent().TestSolve(fullYearDa);
if(fullYearDa.Data.TryGetValue(0,out var fullRaw)&&fullRaw is EawModelGoo fullGoo&&fullGoo.Value.ResolvedEpbModel?.IsResolved==true)
{
    var fullHourly=BuildingEnergyCalculationCoordinator.Execute(fullGoo.Value);
    Check(fullHourly.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,"SIA+8760 hourly Calculate completes",fullHourly.Diagnostics.Summary);
    var fullMonthly=BuildingEnergyCalculationCoordinator.ExecuteHourlyAggregatedMonthly(fullGoo.Value);
    Check(fullMonthly.Status==IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Completed,"SIA+8760 monthly projection completes",fullMonthly.Diagnostics.Summary);
}
else Check(false,"SIA+8760 EPB Model resolves");

// Bidirectional airflow must fail resolved model rather than silently become order-dependent.
var bidirectional=EawResolvedEpbModelMaterializer.Create(construction,climate,uses,null,new[]{
    new EawInterzoneAirflowDefinition("ZA","ZB",0.02,source),
    new EawInterzoneAirflowDefinition("ZB","ZA",0.01,source),
},systems);
Check(!bidirectional.IsResolved, "bidirectional airflow fails closed");
Check(bidirectional.Diagnostics.Any(x=>x.Contains("REQUIRES_ZONE_MERGE",StringComparison.Ordinal)), "bidirectional diagnostic requires zone merge");

if(failures.Count>0)
{
    Console.Error.WriteLine("PHASE 7.22 RESOLVED MODEL / MATERIALIZER / ANNEX-D TESTS FAILED\n"+string.Join("\n",failures));
    return 1;
}
Console.WriteLine("PHASE 7.22 RESOLVED MODEL / M1-6 / SYSTEM OWNERSHIP / MATERIALIZER / ANNEX-D PASS");
return 0;

static EawIncidentSolarField ConstantExternalField(EawResolvedEpbModel resolvedModel,double value)
{
    var required=resolvedModel.BuildingModel.SurfaceElements
        .Where(e=>e.Condition==BoundaryConditionKind.Outdoors && e.AreaM2>1e-9 && e.Kind is SurfaceElementKind.OpaqueWall or SurfaceElementKind.OpaqueRoof or SurfaceElementKind.OpaqueFloor or SurfaceElementKind.Window or SurfaceElementKind.Rooflight or SurfaceElementKind.Door)
        .ToDictionary(e=>e.SurfaceElementId,e=>(EawIncidentSolarElementSeries)new(
            e.SurfaceElementId,e.AreaM2,Enumerable.Repeat(value,resolvedModel.Climate.Samples.Count).ToArray()),StringComparer.Ordinal);
    return new EawIncidentSolarField(EawSolarIrradianceMethod.ExternalRaytracing,resolvedModel.ModelId,"TEST_GEOMETRY",
        EawExternalSolarIrradianceImporter.ClimateFingerprint(resolvedModel.Climate),resolvedModel.Climate.Samples.Count,1.0,required,true,
        new[]{"EXTERNAL_SOLAR_TEST_FIELD"});
}

static BuildingModelSnapshot BuildShadingModel()
{
    var wall=new BoundaryRecord{BoundaryId="EXT-SHADE",BuildingId="B",StoreyId="S",ZoneId="ZA",GeometryRevision="WG",Role=BoundaryRole.Wall,
        Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=20,NetOpaqueAreaM2=16,
        TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3,OpeningIds=new[]{"O-SHADE"}};
    var opening=new OpeningRecord{OpeningId="O-SHADE",SourceOpeningId="O-SHADE",SourceAreaM2=4,BuildingId="B",StoreyId="S",ZoneId="ZA",HostBoundaryId="EXT-SHADE",
        SurfaceElementId="SE-WIN-SHADE",GeometryRevision="OG",AreaM2=4,WidthM=2,HeightM=2,TiltDegrees=90,AzimuthDegrees=180,Representation=OpeningRepresentationKind.PlanarExact2D};
    return new BuildingModelSnapshot{ModelId="P722_SHADE",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=300,ZoneIds=new[]{"ZA"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"ZA"}}},
        Zones=new[]{new ZoneRecord{ZoneId="ZA",BuildingId="B",StoreyId="S",GeometryRevision="ZA",LevelIndex=0,ComponentIndex=0,VolumeM3=300,FloorAreaM2=100}},
        Boundaries=new[]{wall},Openings=new[]{opening},
        SurfaceElements=new[]{new SurfaceElementRecord{SurfaceElementId="SE-OPAQUE-SHADE",ParentBoundaryId="EXT-SHADE",BuildingId="B",StoreyId="S",ZoneId="ZA",GeometryRevision="WG",SurfaceDomainId="SD",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=16,TiltDegrees=90,AzimuthDegrees=180}},
        Validation=Array.Empty<ValidationMessage>()};
}

static BuildingModelSnapshot BuildGroundModel(bool includeGroundRegion,bool includeGroundJunction=false,bool junctionReferencesGroundBoundary=true)
{
    var ground=new BoundaryRecord
    {
        BoundaryId="GR-F",BuildingId="BG",StoreyId="SG",ZoneId="ZG",GeometryRevision=includeGroundRegion?"GR-CURRENT":"GR-STALE",
        Role=BoundaryRole.Floor,Condition=BoundaryConditionKind.Ground,ThermalTreatment=ThermalBoundaryTreatment.GroundCoupled,
        GrossAreaM2=100,NetOpaqueAreaM2=100,FloorLikeAreaM2=100,TiltDegrees=180,AzimuthDegrees=0,
        MinimumElevationM=0,MaximumElevationM=0,
    };
    return new BuildingModelSnapshot
    {
        ModelId="P722_GROUND_STABLE_ID",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="BG",GeometryRevision=includeGroundRegion?"BG-CURRENT":"BG-STALE",VolumeM3=300,ZoneIds=new[]{"ZG"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="SG",BuildingId="BG",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"ZG"}}},
        Zones=new[]{new ZoneRecord{ZoneId="ZG",BuildingId="BG",StoreyId="SG",GeometryRevision=includeGroundRegion?"ZG-CURRENT":"ZG-STALE",LevelIndex=0,ComponentIndex=0,VolumeM3=300,FloorAreaM2=100}},
        Boundaries=new[]{ground},
        GroundContactRegions=includeGroundRegion
            ? new[]{new GroundContactRegionRecord{GroundContactRegionId="GCR-1",BuildingId="BG",FloorAreaM2=100,ExposedPerimeterM=40,GroundElevationM=0,FloorElevationM=0,MeanBasementDepthM=0,ZoneIds=new[]{"ZG"},GroundBoundaryIds=new[]{"GR-F"}}}
            : Array.Empty<GroundContactRegionRecord>(),
        AnalyticalJunctions=includeGroundJunction
            ? new[]{new AnalyticalJunctionRecord{JunctionId="J-GROUND-RECOVERY",BuildingId="BG",Topology=AnalyticalJunctionTopologyKind.GroundFloorExternalWall,LengthM=40,ReferenceDimensionBasis=AnalyticalDimensionBasisKind.External,ZoneIds=new[]{"ZG"},BoundaryIds=new[]{junctionReferencesGroundBoundary?"GR-F":"LEGACY-WALL-ID"},GeometryBasis="fixture exact ground-floor external perimeter",GeometryConfidence=1}}
            : Array.Empty<AnalyticalJunctionRecord>(),
        Validation=Array.Empty<ValidationMessage>(),
    };
}

static EawConstructionAssignment BuildGroundConstruction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("LG","massive ground",0.20,new EpbMaterialThermalProperty(0.20,null,source),source)
    {DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var c=new EpbOpaqueConstruction("CG","ground fixture",new IEpbConstructionLayer[]{layer},source);
    var floorPerf=Performance(0.35,source);
    var wallPerf=Performance(0.50,source);
    var floor=new EawAssignedOpaqueConstruction(EawConstructionRole.GroundFloor,"GROUND_FLOOR",c,floorPerf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.0,"Ground",source);
    var wall=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",c,wallPerf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    return ConstructionAssignmentMaterializer.Create(model,new[]{floor,wall});
}

static EawConstructionAssignment BuildShadingConstruction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source){DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var opaque=new EpbOpaqueConstruction("C","wall",new IEpbConstructionLayer[]{layer},source);var perf=Performance(0.5,source);
    var assigned=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",opaque,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    var fperf=new EpbFenestrationThermalPerformance("FIX",EpbFenestrationProductKind.Window,1.2,null,null,1.1,1.3,0.04,null,EpbThermalTransmittanceSourceKind.ProjectOverride,source,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
    var window=new EawAssignedWindowConstruction(EawConstructionRole.Window,"WIN",fperf,0.60,0.70,0.8,"Outdoors",source);
    return ConstructionAssignmentMaterializer.Create(model,new[]{assigned},window);
}

static EpbClimateDataset BuildSunnyClimate(EpbSourceReference source)
{
    var start=new DateTimeOffset(2025,7,1,0,0,0,TimeSpan.Zero);
    var samples=Enumerable.Range(0,24).Select(i=>
    {
        var sun=i is >=7 and <=17;return new EpbWeatherSample(start.AddHours(i),26,0.50,sun?650:0,sun?800:0,sun?100:0,2,DayOfYear:182,ClockHour:i+1);
    }).ToArray();
    return new EpbClimateDataset("P722_SHADE_SUN","CUSTOM",47,15,350,samples,source,
        new EpbWeatherDatasetMetadata("P722 sunny shading fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Tuesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Overhang hourly solar fixture"));
}

BuildingModelSnapshot BuildLegacySingleZoneModel()
{
    var boundary=new BoundaryRecord
    {
        BoundaryId="EXT-A",BuildingId="B",StoreyId="S",ZoneId="ZA",GeometryRevision="EXT-AG",Role=BoundaryRole.Wall,
        Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=20,NetOpaqueAreaM2=20,
        TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3,
    };
    return new BuildingModelSnapshot
    {
        ModelId="P722_ISO13790_SINGLE",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=300,ZoneIds=new[]{"ZA"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"ZA"}}},
        Zones=new[]{new ZoneRecord{ZoneId="ZA",BuildingId="B",StoreyId="S",GeometryRevision="ZA",LevelIndex=0,ComponentIndex=0,VolumeM3=300,FloorAreaM2=100}},
        Boundaries=new[]{boundary},
        SurfaceElements=new[]{new SurfaceElementRecord{SurfaceElementId="SE-EXT-A",ParentBoundaryId="EXT-A",BuildingId="B",StoreyId="S",ZoneId="ZA",GeometryRevision="EXT-AG",SurfaceDomainId="SD-EXT-A",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=180}},
        Validation=Array.Empty<ValidationMessage>(),
    };
}

BuildingModelSnapshot BuildModel()
{
    BoundaryRecord B(string id,string z,BoundaryConditionKind c,double area,double az,string adj="",string pair="")=>new()
    {
        BoundaryId=id,BuildingId="B",StoreyId="S",ZoneId=z,GeometryRevision=id+"G",Role=BoundaryRole.Wall,Condition=c,
        ThermalTreatment=c==BoundaryConditionKind.AdjacentZone?ThermalBoundaryTreatment.CoupledToAdjacentZone:ThermalBoundaryTreatment.External,
        AdjacentZoneId=adj,PairId=pair,GrossAreaM2=area,NetOpaqueAreaM2=area,TiltDegrees=90,AzimuthDegrees=az,MinimumElevationM=0,MaximumElevationM=3,
    };
    return new BuildingModelSnapshot
    {
        ModelId="P722_NATIVE",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=600,ZoneIds=new[]{"ZA","ZB"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"ZA","ZB"}}},
        Zones=new[]{
            new ZoneRecord{ZoneId="ZA",BuildingId="B",StoreyId="S",GeometryRevision="ZA",LevelIndex=0,ComponentIndex=0,VolumeM3=300,FloorAreaM2=100},
            new ZoneRecord{ZoneId="ZB",BuildingId="B",StoreyId="S",GeometryRevision="ZB",LevelIndex=0,ComponentIndex=1,VolumeM3=300,FloorAreaM2=100},
        },
        Boundaries=new[]{
            B("EXT-A","ZA",BoundaryConditionKind.Outdoors,20,180),
            B("AB-A","ZA",BoundaryConditionKind.AdjacentZone,12,90,"ZB","PAIR_AB"),
            B("EXT-B","ZB",BoundaryConditionKind.Outdoors,20,0),
            B("AB-B","ZB",BoundaryConditionKind.AdjacentZone,12,270,"ZA","PAIR_AB"),
        },
        SurfaceElements=new[]{
            new SurfaceElementRecord{SurfaceElementId="SE-EXT-A",ParentBoundaryId="EXT-A",BuildingId="B",StoreyId="S",ZoneId="ZA",GeometryRevision="EXT-AG",SurfaceDomainId="SD-EXT-A",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=180},
            new SurfaceElementRecord{SurfaceElementId="SE-EXT-B",ParentBoundaryId="EXT-B",BuildingId="B",StoreyId="S",ZoneId="ZB",GeometryRevision="EXT-BG",SurfaceDomainId="SD-EXT-B",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=0},
        },Validation=Array.Empty<ValidationMessage>()
    };
}

static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source)
    {DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var c=new EpbOpaqueConstruction("C","fixture wall",new IEpbConstructionLayer[]{layer},source);
    var perf=Performance(0.5,source);
    var external=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    var inter=new EawAssignedOpaqueConstruction(EawConstructionRole.InternalWall,"INT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.0,"AdjacentZone",source);
    return ConstructionAssignmentMaterializer.Create(model,new[]{external,inter});
}

static EpbConstructionThermalPerformance Performance(double u,EpbSourceReference source)
{
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0,u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
}

static EpbClimateDataset BuildClimate(EpbSourceReference source)
{
    var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
    var s=Enumerable.Range(0,24).Select(i=>new EpbWeatherSample(start.AddHours(i),5+3*Math.Sin(i/24d*2*Math.PI),0.60,0,0,0,2,DayOfYear:1,ClockHour:i+1)).ToArray();
    return new EpbClimateDataset("P722_CLIMATE","CUSTOM",47,15,350,s,source,
        new EpbWeatherDatasetMetadata("P722 short fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Phase 7.22 native fixture"));
}

static EpbClimateDataset BuildFullYearClimate(EpbSourceReference source)
{
    var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
    var samples=Enumerable.Range(0,8760).Select(i=>
    {
        var t=start.AddHours(i);var seasonal=9+11*Math.Sin((t.DayOfYear-80)/365d*2*Math.PI);var daily=3*Math.Sin((t.Hour-8)/24d*2*Math.PI);
        return new EpbWeatherSample(t,seasonal+daily,0.60,0,0,0,2,DayOfYear:t.DayOfYear,ClockHour:t.Hour+1);
    }).ToArray();
    return new EpbClimateDataset("P722_CLIMATE_8760","CUSTOM",47,15,350,samples,source,
        new EpbWeatherDatasetMetadata("P722 8760 fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Full-year SIA ownership fixture"));
}

static EpbClimateDataset BuildConstantClimate(EpbSourceReference source,double dryBulbCelsius)
{
    var start=new DateTimeOffset(2025,7,1,0,0,0,TimeSpan.Zero);
    var s=Enumerable.Range(0,24).Select(i=>new EpbWeatherSample(start.AddHours(i),dryBulbCelsius,0.60,0,0,0,2,DayOfYear:182,ClockHour:i+1)).ToArray();
    return new EpbClimateDataset("P722_CLIMATE_CONSTANT","CUSTOM",47,15,350,s,source,
        new EpbWeatherDatasetMetadata("P722 constant fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Tuesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Phase 7.22 ventilation-control fixture"));
}
