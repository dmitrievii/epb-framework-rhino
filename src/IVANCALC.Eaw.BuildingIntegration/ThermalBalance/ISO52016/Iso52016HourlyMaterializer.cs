using Ivancalc.Epb.En15193;
using System.Diagnostics;
using IVANCALC.Epb.Core.Performance;
using System.Globalization;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.En16798;
using IVANCALC.Epb.Iso52010;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.BuildingIntegration;

public sealed record EawIso52016HourlyMaterialization(
    EawResolvedEpbModel ResolvedModel,
    IReadOnlyDictionary<string,Iso52016HourlySolverInput> InputsByZoneId,
    IReadOnlyDictionary<string,IReadOnlyList<EpbHourlyOperatingState>> OperatingStatesByZoneId,
    IReadOnlyList<double> SolarHeightDegrees,
    IReadOnlyList<string> Diagnostics)
{
    /// <summary>Operating states that own ventilation runtime. Normally identical to the zone operating states;
    /// an explicit RLT OperatingProfileId may override them without changing gains or temperature criteria.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<EpbHourlyOperatingState>> VentilationOperatingStatesByZoneId { get; init; }
        = new Dictionary<string,IReadOnlyList<EpbHourlyOperatingState>>(StringComparer.Ordinal);

    /// <summary>Scheduled/base outdoor airflow before state-dependent night free cooling. This is retained as
    /// auditable materialization evidence; the executor recomputes the actual hour using the previous-hour state.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<double>> ScheduledVentilationAirflowCubicMetresPerSecondByZoneId { get; init; }
        = new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);

    public EawIncidentSolarField? IncidentSolarField { get; init; }

    /// <summary>Prepared weather time axis including any ISO 52016 initialization hours prepended by the materializer.</summary>
    public IReadOnlyList<EpbWeatherSample> PreparedWeatherSamples { get; init; } = Array.Empty<EpbWeatherSample>();

    /// <summary>Prepared ISO 52010 solar azimuth series on the same initialization/reporting axis; null means azimuth is undefined at that step.</summary>
    public IReadOnlyList<double?> SolarAzimuthDegrees { get; init; } = Array.Empty<double?>();

    /// <summary>Source/system-owned baseline artificial-light sensible gain before same-hour daylight/shading correction.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<double>> BaseLightingHeatGainWattsByZoneId { get; init; }
        = new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);

    /// <summary>Use-profile-owned process electrical demand. This is operational electricity evidence and is not included in ISO 52016 sensible gains unless a separate heat-conversion owner is authored.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<double>> ProcessElectricalPowerWattsByZoneId { get; init; }
        = new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);

    public bool IsReady => ResolvedModel.IsResolved && InputsByZoneId.Count==ResolvedModel.BuildingModel.Zones.Count && !Diagnostics.Any(x=>x.StartsWith("ERROR:",StringComparison.Ordinal));
}

public static class EawIso52016HourlyMaterializer
{
    private const double InternalFurnitureCapacityPerArea = 10_000d;
    private const double InternalGainsConvectiveFraction = 0.40d;
    private const double SolarGainsConvectiveFraction = 0.10d;
    private const double HeatingEmissionConvectiveFraction = 0.40d;
    private const double CoolingEmissionConvectiveFraction = 0.40d;
    private const double SkyTemperatureDifferenceKelvin = 11d;
    private const int DefaultInitializationHours = 744;

    public static EawIso52016HourlyMaterialization Materialize(EawResolvedEpbModel resolved, EawIncidentSolarField? incidentSolarField = null)
    {
        using var materializeProfile=EpbExecutionProfiler.Measure("Materializer.PrepareZonesAndSolar");
        ArgumentNullException.ThrowIfNull(resolved);
        if(!resolved.IsResolved) throw new InvalidOperationException("Resolved EPB Model is not ready: "+string.Join("; ",resolved.Diagnostics));
        var model=resolved.BuildingModel;var climate=resolved.Climate;var diagnostics=new List<string>();
        ValidateIncidentSolarField(resolved, incidentSolarField);
        if(incidentSolarField is not null)
        {
            diagnostics.Add($"HOURLY_SOLAR_SOURCE:EXTERNAL_RAYTRACING:targets={incidentSolarField.BySurfaceElementId.Count}");
            diagnostics.Add(incidentSolarField.FixedShadingGeometryIncluded
                ? "HOURLY_FIXED_SHADING_OWNERSHIP:EXTERNAL_RAYTRACING_GEOMETRY; no additional fixed-shading multiplier is applied in ISO 52016 hourly materialization."
                : "HOURLY_FIXED_SHADING_OWNERSHIP:EXTERNAL_FIELD_WITHOUT_DECLARED_FIXED_GEOMETRY.");
        }
        else diagnostics.Add("HOURLY_SOLAR_SOURCE:ISO52010_ORIENTATION_TRANSPOSITION");
        using var weatherScope=EpbExecutionProfiler.Measure("Materializer.WeatherChronology");
        var (samples,initialization,annual)=PrepareSamples(climate);
        weatherScope.Dispose();
        EpbExecutionProfiler.Gauge("climate.hour_count",samples.Count);
        var solarCache=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
        var (solarHeight,solarAzimuth)=PrepareHourlySharedSky(
            resolved,samples,initialization,solarCache,incidentSolarField,diagnostics);
        diagnostics.Add(initialization>0?$"HOURLY_INITIALIZATION_PREPENDED:{initialization}":"HOURLY_SHORT_FIXTURE_NO_INITIALIZATION");
        diagnostics.Add("HOURLY_M1_6_OPERATING_STATE: hourly setpoints and sensible internal gains are materialized from the resolved EpbOccupancyOperatingProfile on the actual climate time axis; explicit Use overrides retain precedence.");
        diagnostics.Add("HOURLY_SYSTEM_PHYSICS_SEPARATION: zone thermal need, installed-capacity limits, ventilation supply control, and downstream COP/EER/carrier conversion remain explicitly separated.");

        var inputs=new Dictionary<string,Iso52016HourlySolverInput>(StringComparer.Ordinal);
        var statesByZone=new Dictionary<string,IReadOnlyList<EpbHourlyOperatingState>>(StringComparer.Ordinal);
        var ventilationStatesByZone=new Dictionary<string,IReadOnlyList<EpbHourlyOperatingState>>(StringComparer.Ordinal);
        var scheduledVentilationFlowByZone=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
        var baseLightingByZone=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
        var processElectricalByZone=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
        EpbExecutionProfiler.Gauge("building.envelope_element_count",model.SurfaceElements.Count+model.Openings.Count);
        EpbExecutionProfiler.Gauge("building.openings",model.Openings.Count);
        foreach(var zone in model.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal))
        {
            using var zoneProfile=EpbExecutionProfiler.Measure("Materializer.Zone."+zone.ZoneId,true);
            if(zone.FloorAreaM2<=0||!double.IsFinite(zone.FloorAreaM2)) throw new InvalidOperationException($"Zone {zone.ZoneId} has invalid useful floor area {zone.FloorAreaM2} m².");
            var use=resolved.UseByZoneId[zone.ZoneId];
            if(!resolved.OperatingContextByZoneId.TryGetValue(zone.ZoneId,out var operating))
                throw new InvalidOperationException($"Zone {zone.ZoneId} has no resolved hourly operating context.");
            var elements=new List<Iso52016ElementInput>();
            var zoneBoundaries=model.Boundaries.Where(b=>b.ZoneId==zone.ZoneId).OrderBy(b=>b.BoundaryId,StringComparer.Ordinal).ToArray();
            var boundaryById=zoneBoundaries.ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);

            // Exterior solar/transmission ownership is surface-element based so a free-form parent boundary may
            // legitimately contribute separate wall/roof/floor elements with independent irradiation.
            var exteriorSurfaceElements=model.SurfaceElements
                .Where(e=>e.ZoneId==zone.ZoneId && e.Condition==BoundaryConditionKind.Outdoors && e.AreaM2>1e-9
                    && e.Kind is SurfaceElementKind.OpaqueWall or SurfaceElementKind.OpaqueRoof or SurfaceElementKind.OpaqueFloor)
                .OrderBy(e=>e.SurfaceElementId,StringComparer.Ordinal)
                .ToArray();
            foreach(var element in exteriorSurfaceElements)
            {
                if(!boundaryById.TryGetValue(element.ParentBoundaryId,out var host))
                    throw new InvalidOperationException($"Surface element {element.SurfaceElementId} references missing parent boundary {element.ParentBoundaryId}.");
                if(host.ThermalTreatment!=ThermalBoundaryTreatment.External) continue;
                elements.Add(BuildOpaqueExterior(resolved,host,element,solarCache,samples,incidentSolarField));
            }

            // Backward compatibility for pre-SurfaceElement BuildingCreator fixtures is retained only for the
            // standard ISO 52010 route. External raytracing is identity-sensitive and therefore fails closed
            // rather than inventing SurfaceElementIds from legacy BoundaryIds.
            if(exteriorSurfaceElements.Length==0 && incidentSolarField is null)
            {
                foreach(var host in zoneBoundaries
                    .Where(b=>b.Condition==BoundaryConditionKind.Outdoors && b.ThermalTreatment==ThermalBoundaryTreatment.External && b.NetOpaqueAreaM2>1e-9)
                    .OrderBy(b=>b.BoundaryId,StringComparer.Ordinal))
                    elements.Add(BuildOpaqueExteriorLegacy(resolved,host,solarCache,samples));
                if(zoneBoundaries.Any(b=>b.Condition==BoundaryConditionKind.Outdoors && b.ThermalTreatment==ThermalBoundaryTreatment.External && b.NetOpaqueAreaM2>1e-9))
                    diagnostics.Add($"HOURLY_LEGACY_BOUNDARY_SOLAR_FALLBACK:{zone.ZoneId}: SurfaceElements are absent; ISO 52010 boundary-level transposition is used for backward compatibility. External Raytracing is not permitted on this legacy topology.");
            }

            foreach(var b in zoneBoundaries)
            {
                if(b.NetOpaqueAreaM2<=1e-9) continue;
                if(b.Condition==BoundaryConditionKind.Ground && b.ThermalTreatment==ThermalBoundaryTreatment.GroundCoupled)
                    elements.Add(BuildGround(resolved,b));
                else if(b.Condition==BoundaryConditionKind.AdjacentZone && b.ThermalTreatment==ThermalBoundaryTreatment.CoupledToAdjacentZone)
                    elements.Add(BuildInterzone(resolved,b));
            }
            foreach(var opening in model.Openings.Where(o=>o.ZoneId==zone.ZoneId && o.AreaM2>1e-9).OrderBy(o=>o.OpeningId,StringComparer.Ordinal))
            {
                var host=model.Boundaries.FirstOrDefault(b=>b.BoundaryId==opening.HostBoundaryId);
                if(host is null || host.Condition!=BoundaryConditionKind.Outdoors || host.ThermalTreatment!=ThermalBoundaryTreatment.External) continue;
                elements.Add(BuildWindow(resolved,opening,solarCache,samples,incidentSolarField));
                var windowOverride=resolved.ConstructionContext.WindowOverride(opening.OpeningId);
                if(windowOverride?.ActivatedSolarEnergyTransmittance is { } activeGTot &&
                   !string.Equals(windowOverride.SolarProtectionType,"NONE",StringComparison.OrdinalIgnoreCase))
                {
                    var simpleMode=EawSimpleSolarProtectionReferenceControl.Normalize(windowOverride.SolarProtectionHourlyControl);
                    diagnostics.Add(simpleMode==EawSimpleSolarProtectionReferenceControl.Off
                        ? $"HOURLY_SOLAR_PROTECTION_OPEN_ONLY:{opening.OpeningId}: active gTot={activeGTot:R} is retained as monthly/product evidence; direct hourly control is OFF unless an explicit Stage-E / ISO 52016-3 owner is connected."
                        : $"HOURLY_SIMPLE_SOLAR_PROTECTION_AVAILABLE:{opening.OpeningId}: mode={simpleMode}; active-gTot={activeGTot:R}; incident-plane irradiance thresholds are ISO 52016-3 reference-derived. Explicit Stage-E / ISO 52016-3 control supersedes the simplified owner.");
                }
            }
            if(elements.Count==0) throw new InvalidOperationException($"Zone {zone.ZoneId} has no ISO 52016 thermal elements after resolved ownership/materialization.");

            var outside=samples.Select(x=>x.DryBulbTemperatureC).ToArray();
            var duration=Enumerable.Repeat(3600d,samples.Count).ToArray();
            var months=samples.Select(x=>AggregationMonth(x.Timestamp,climate.Metadata?.TimestampMeaning)).ToArray();
            var states=samples.Select(x=>EawHourlyOperatingProfileResolver.MaterializeHour(operating.OperatingProfile,x,climate.Metadata?.TimestampMeaning)).ToArray();
            statesByZone[zone.ZoneId]=states;

            var gains=new double[samples.Count];
            var hSet=new double[samples.Count];
            var cSet=new double[samples.Count];
            var hveSeries=new double[samples.Count];
            var supply=outside.ToArray();
            var system=operating.SystemOwnership;
            IReadOnlyList<EpbHourlyOperatingState> ventilationStates=states;
            if(!string.IsNullOrWhiteSpace(system.VentilationOperatingProfileId))
            {
                try
                {
                    var ventilationProfile=En16798Schedules.Get(system.VentilationOperatingProfileId);
                    ventilationStates=samples.Select(x=>EawHourlyOperatingProfileResolver.MaterializeHour(ventilationProfile,x,climate.Metadata?.TimestampMeaning)).ToArray();
                    diagnostics.Add($"HOURLY_VENTILATION_OPERATING_PROFILE_OVERRIDE:{zone.ZoneId}:{system.VentilationOperatingProfileId}: RLT schedule controls ventilation runtime only; zone gains/setpoints retain their resolved Indoor Conditions profile.");
                }
                catch(Exception ex) when(ex is KeyNotFoundException or ArgumentException)
                {
                    diagnostics.Add($"ERROR:HOURLY_VENTILATION_OPERATING_PROFILE_UNKNOWN:{zone.ZoneId}:{system.VentilationOperatingProfileId}:{ex.Message}");
                }
            }
            ventilationStatesByZone[zone.ZoneId]=ventilationStates;
            var scheduledVentilationFlow=new double[samples.Count];
            var explicitLightingPower=system.LightingSpecificConnectedPowerWattsPerSquareMetre;
            var lightingMissing=system.LightingSystemAssigned && explicitLightingPower is null && states.Any(x=>x.LightingGainWm2 is null);
            if(explicitLightingPower is { } connectedPower)
                diagnostics.Add($"HOURLY_LIGHTING_POWER_SYSTEM:{zone.ZoneId}: connected={connectedPower.ToString("0.###",CultureInfo.InvariantCulture)} W/m²; hourly sensible gain = connected power × resolved lighting factor.");
            else if(lightingMissing)
                diagnostics.Add($"HOURLY_LIGHTING_GAIN_UNRESOLVED:{zone.ZoneId}: installed lighting ownership exists but neither connected lighting power nor operating-profile lighting heat-gain density is available; no lighting heat is invented.");
            if(!system.LightingSystemAssigned)
                diagnostics.Add($"HOURLY_LIGHTING_NOT_ASSIGNED:{zone.ZoneId}: operating-profile lighting factor is retained in the operating-state evidence but contributes no sensible gain.");

            var baseLightingHeatGain=new double[samples.Count];
            var processElectricalPower=new double[samples.Count];
            var useFallbackHeat=false;var useFallbackCool=false;var ventilationFallback=false;
            if(operating.OperatingProfile.ProcessLoadReference is { } processRef)
                diagnostics.Add($"HOURLY_PROCESS_LOAD_REFERENCE:{zone.ZoneId}:connected={processRef.ConnectedElectricalPowerWm2.ToString("0.###",CultureInfo.InvariantCulture)} W/m²;schedule={processRef.ScheduleKind};zone-sensible-fraction={(processRef.ZoneSensibleHeatGainFraction?.ToString("0.###",CultureInfo.InvariantCulture)??"UNRESOLVED")}; source={processRef.Provenance.StandardId}; operational electricity is kept separate from ISO 52016 internal gains.");
            if(operating.OperatingProfile.VentilationRequirementReference is { } ventReq)
                diagnostics.Add($"HOURLY_VENTILATION_REQUIREMENT_REFERENCE:{zone.ZoneId}:non-person={(ventReq.NonPersonOutdoorAirLpsM2?.ToString("0.###",CultureInfo.InvariantCulture)??"n/a")} l/(s·m²);process={(ventReq.ProcessOutdoorAirLpsM2?.ToString("0.###",CultureInfo.InvariantCulture)??"n/a")} l/(s·m²);person={(ventReq.PersonOutdoorAirLpsM2?.ToString("0.###",CultureInfo.InvariantCulture)??"UNRESOLVED")}; requirement-only, never actual airflow.");
            for(var i=0;i<samples.Count;i++)
            {
                var state=states[i];
                var lighting=system.LightingSystemAssigned
                    ? explicitLightingPower is { } pConnected ? pConnected*Math.Clamp(state.LightingFactor,0d,1d) : state.LightingGainWm2??0d
                    : 0d;
                baseLightingHeatGain[i]=zone.FloorAreaM2*lighting;
                processElectricalPower[i]=zone.FloorAreaM2*(state.ProcessElectricalPowerWm2??0d);
                gains[i]=zone.FloorAreaM2*((state.OccupantsDryGainWm2??0d)+(state.AppliancesGainWm2??0d)+lighting);

                if(use.HeatingSetpointIsOverride) hSet[i]=use.HeatingSetpointCelsius;
                else if(state.MinOperativeTemperatureC is { } hs) hSet[i]=hs;
                else { hSet[i]=use.HeatingSetpointCelsius; useFallbackHeat=true; }

                if(use.CoolingSetpointIsOverride) cSet[i]=use.CoolingSetpointCelsius??100d;
                else if(state.MaxOperativeTemperatureC is { } cs) cSet[i]=cs;
                else { cSet[i]=use.CoolingSetpointCelsius??100d; useFallbackCool=true; }
                if(cSet[i]<hSet[i]) throw new InvalidOperationException($"Zone {zone.ZoneId} resolved cooling criterion {cSet[i]:0.###} °C below heating criterion {hSet[i]:0.###} °C at hourly index {i}.");

                var ventilationState=ventilationStates[i];
                var airflow=EawHourlyVentilationRuntimeController.ResolveBase(system,ventilationState,zone.FloorAreaM2);
                scheduledVentilationFlow[i]=airflow.OutdoorAirflowCubicMetresPerSecond;
                if(!system.MechanicalVentilationInstalled) ventilationFallback=true;
                hveSeries[i]=Iso52016AnnexD.VentilationHeatTransferCoefficientWattsPerKelvin(airflow.OutdoorAirflowCubicMetresPerSecond,climate.ElevationM);
            }
            scheduledVentilationFlowByZone[zone.ZoneId]=scheduledVentilationFlow;
            baseLightingByZone[zone.ZoneId]=baseLightingHeatGain;
            processElectricalByZone[zone.ZoneId]=processElectricalPower;
            if(useFallbackHeat) diagnostics.Add($"HOURLY_HEATING_CRITERION_B8110_FALLBACK:{zone.ZoneId}: operating profile has missing hourly minimum operative temperature in at least one state.");
            if(useFallbackCool) diagnostics.Add($"HOURLY_COOLING_CRITERION_B8110_FALLBACK:{zone.ZoneId}: operating profile has missing hourly maximum operative temperature in at least one state.");
            if(ventilationFallback) diagnostics.Add($"HOURLY_AIRFLOW_FALLBACK:{zone.ZoneId}: EN16798_REQUIREMENT_AS_ACTUAL_OCCUPANCY_GATED; installed/system airflow has priority when supplied.");
            else diagnostics.Add($"HOURLY_AIRFLOW_SYSTEM:{zone.ZoneId}: installed mechanical design airflow is converted to actual hourly airflow by {system.VentilationRuntimeControl}; it is no longer interpreted as 24/7 constant actual flow.");
            if(system.MechanicalVentilationInstalled)
            {
                diagnostics.Add($"HOURLY_MECHANICAL_VENTILATION_RUNTIME:{zone.ZoneId}:mode={system.VentilationRuntimeControl};min-occupied={system.MinimumOccupiedMechanicalFlowFraction.ToString("0.###",CultureInfo.InvariantCulture)};unoccupied={system.UnoccupiedMechanicalFlowFraction.ToString("0.###",CultureInfo.InvariantCulture)};schedule={system.VentilationOperatingProfileId??"ZONE_OPERATING_PROFILE"}; provenance=EAW_INTERIM_RUNTIME_CONTROLLER_NOT_EN16798_7.");
                diagnostics.Add($"HOURLY_VENTILATION_SUPPLY_CONTROL:{zone.ZoneId}:{system.VentilationSupplyControl}:{system.HeatRecoveryControl}; bypass-available={system.SummerBypassAvailable}.");
                if(system.VentilationSupplyControl==EawVentilationSupplyControlMode.FixedSupplyTemperature)
                    for(var i=0;i<supply.Length;i++) supply[i]=system.FixedSupplyAirTemperatureCelsius!.Value;
                else if(system.VentilationSupplyControl==EawVentilationSupplyControlMode.HeatRecovery)
                    diagnostics.Add($"HOURLY_HEAT_RECOVERY_EXECUTOR_CONTROL:{zone.ZoneId}: η={system.SensibleHeatRecoveryEfficiency!.Value.ToString("0.###",CultureInfo.InvariantCulture)}; supply temperature is resolved at execution time from previous-hour return-air state; AUTO_BYPASS, when selected, is an explicit EAW free-cooling control rule rather than a normative default.");
            }
            if(system.NightVentilationControl==EawNightVentilationControlMode.FreeCooling)
                diagnostics.Add($"HOURLY_NIGHT_VENTILATION_CONTROLLER:{zone.ZoneId}:qv={system.NightVentilationAirflowCubicMetresPerSecond!.Value.ToString("0.#####",CultureInfo.InvariantCulture)} m3/s;duration={system.NightVentilationHoursPerDay!.Value.ToString("0.###",CultureInfo.InvariantCulture)} h/day;window=OVERNIGHT_END_06_LOCAL;thermal-rule=EAW_FREE_COOLING;not-EN16798-default.");
            if(system.HeatingPerformanceCoefficient is { } hp)
                diagnostics.Add($"HOURLY_HEATING_PERFORMANCE_EVIDENCE:{zone.ZoneId}:{system.HeatingPerformanceKind}:{hp.ToString("0.###",CultureInfo.InvariantCulture)}:carrier={system.HeatingEnergyCarrierId??"UNRESOLVED"}; retained for downstream final-energy conversion.");
            if(system.CoolingPerformanceCoefficient is { } cp)
                diagnostics.Add($"HOURLY_COOLING_PERFORMANCE_EVIDENCE:{zone.ZoneId}:{system.CoolingPerformanceKind}:{cp.ToString("0.###",CultureInfo.InvariantCulture)}:carrier={system.CoolingEnergyCarrierId??"UNRESOLVED"}; retained for downstream final-energy conversion.");
            if(operating.SystemOwnership.SummerBypassAvailable)
                diagnostics.Add($"HOURLY_SUMMER_BYPASS_AVAILABLE:{zone.ZoneId}: physical bypass availability is preserved; hourly activation occurs only when the selected heat-recovery controller requests it.");

            var interzoneIds=elements.Where(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone).Select(e=>e.ElementId).ToArray();
            IReadOnlyDictionary<string,IReadOnlyList<double>>? adjacent=null;
            if(interzoneIds.Length>0)
            {
                adjacent=interzoneIds.ToDictionary(id=>id,id=>(IReadOnlyList<double>)Enumerable.Repeat(20d,samples.Count).ToArray(),StringComparer.Ordinal);
                diagnostics.Add($"ANNEXD_COORDINATOR_PLACEHOLDER:{zone.ZoneId}: materialized adjacent-surface arrays are never executed directly; EawIso52016HourlyExecutor replaces every step from previous-hour adjacent surface state.");
            }
            var boundary=new Iso52016HourlyBoundaryInput(duration,outside,supply,hveSeries,gains,hSet,cSet,
                solarCache.Where(kv=>elements.Any(e=>(e.Kind is Iso52016ElementKind.OpaqueExterior or Iso52016ElementKind.TransparentExterior) && e.SolarOrientationId==kv.Key)).ToDictionary(kv=>kv.Key,kv=>kv.Value,StringComparer.Ordinal),months,adjacent);
            var thermalBridge=ThermalBridgeForZone(resolved.ConstructionContext,zone.ZoneId,model.Zones.Count,diagnostics);
            var maxHeating=EawHvacCapacityLimits.Resolve(system.HeatingSystemInstalled,system.MaximumHeatingPowerWatts,zone.ZoneId,"Heating");
            var maxCooling=EawHvacCapacityLimits.Resolve(system.CoolingSystemInstalled,system.MaximumCoolingPowerWatts,zone.ZoneId,"Cooling");
            diagnostics.Add($"HOURLY_INSTALLED_CAPACITY_LIMIT:{zone.ZoneId}:PH={maxHeating.ToString("0.###",CultureInfo.InvariantCulture)} W;PC={maxCooling.ToString("0.###",CultureInfo.InvariantCulture)} W.");
            // The precise source (declared versus 1 MW numerical default) is
            // carried by ownership diagnostics, not inferred from a non-null
            // resolved number that could itself be the numerical fallback.
            diagnostics.Add($"HOURLY_UNIFIED_EMITTER:{zone.ZoneId}:PH={maxHeating.ToString("0.###",CultureInfo.InvariantCulture)} W;PC={maxCooling.ToString("0.###",CultureInfo.InvariantCulture)} W; provenance=SYSTEM_OWNERSHIP_DIAGNOSTICS.");
            var zoneInput=new Iso52016ZoneInput(zone.ZoneId,zone.FloorAreaM2,InternalFurnitureCapacityPerArea*zone.FloorAreaM2,thermalBridge,
                InternalGainsConvectiveFraction,SolarGainsConvectiveFraction,HeatingEmissionConvectiveFraction,CoolingEmissionConvectiveFraction,
                maxHeating,maxCooling,SkyTemperatureDifferenceKelvin);
            var initialTemperature=hSet.Length>0?hSet[0]:use.HeatingSetpointCelsius;
            var input=new Iso52016HourlySolverInput(zoneInput,elements,boundary,initialization,annual,initialTemperature,
                Iso52016Standard.Source("6.5",note:"Phase 7.22 Resolved EPB Model hourly materialization; M1-6 operating-state schedule and explicit System ownership are resolved before the ISO 52016 matrix."));
            input.Validate();
            inputs[zone.ZoneId]=input;
        }
        return new(resolved,inputs,statesByZone,solarHeight,diagnostics)
        {
            VentilationOperatingStatesByZoneId=ventilationStatesByZone,
            ScheduledVentilationAirflowCubicMetresPerSecondByZoneId=scheduledVentilationFlowByZone,
            IncidentSolarField=incidentSolarField,
            PreparedWeatherSamples=samples,
            SolarAzimuthDegrees=solarAzimuth,
            BaseLightingHeatGainWattsByZoneId=baseLightingByZone,
            ProcessElectricalPowerWattsByZoneId=processElectricalByZone,
        };
    }

    /// <summary>
    /// Once-per-materialization, exact hourly ISO 52010 sky, orientation and fixed-shading
    /// preparation. Transposition uses the original unique tilt/azimuth and ISO equations;
    /// only the orientation-independent terms are shared. No global mutable state or stale
    /// climate/geometry caches. External raytracing stays the only owner of its surface fluxes.
    /// </summary>
    private static (IReadOnlyList<double> SolarHeight,IReadOnlyList<double?> SolarAzimuth)
        PrepareHourlySharedSky(EawResolvedEpbModel resolved,
            IReadOnlyList<EpbWeatherSample> prepared,int initialization,
            Dictionary<string,IReadOnlyList<double>> solarCache,
            EawIncidentSolarField? externalSolar,List<string> diagnostics)
    {
        var climate=resolved.Climate;
        var model=resolved.BuildingModel;
        var orientationByKey=new Dictionary<string,(double Tilt,double Azimuth,bool Split)>(StringComparer.Ordinal);
        var shadedWindows=new List<(OpeningRecord Opening,double Width,double Height,
            EawWindowFixedShadingGeometry[] Geometry,string Key,string OrientationKey)>();
        if(externalSolar is null)
        {
            foreach(var zone in model.Zones)
            {
                // Explicit scans avoid adding compiler closure classes to the frozen
                // monolithic Grasshopper source-type roster.
                var boundaries=new List<BoundaryRecord>();
                foreach(var candidate in model.Boundaries)
                    if(candidate.ZoneId==zone.ZoneId)boundaries.Add(candidate);
                var byId=boundaries.ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);
                var exteriors=new List<SurfaceElementRecord>();
                foreach(var candidate in model.SurfaceElements)
                    if(candidate.ZoneId==zone.ZoneId && candidate.Condition==BoundaryConditionKind.Outdoors
                        && candidate.AreaM2>1e-9
                        && candidate.Kind is SurfaceElementKind.OpaqueWall or SurfaceElementKind.OpaqueRoof or SurfaceElementKind.OpaqueFloor)
                        exteriors.Add(candidate);
                foreach(var element in exteriors)
                {
                    if(!byId.TryGetValue(element.ParentBoundaryId,out var host))
                        throw new InvalidOperationException($"Surface element {element.SurfaceElementId} references missing parent boundary {element.ParentBoundaryId}.");
                    if(host.ThermalTreatment!=ThermalBoundaryTreatment.External)continue;
                    TrackHourlyOrientation(orientationByKey,element.TiltDegrees,element.AzimuthDegrees,false);
                }
                if(exteriors.Count==0)
                {
                    foreach(var host in boundaries)
                        if(host.Condition==BoundaryConditionKind.Outdoors
                            && host.ThermalTreatment==ThermalBoundaryTreatment.External
                            && host.NetOpaqueAreaM2>1e-9)
                            TrackHourlyOrientation(orientationByKey,host.TiltDegrees,host.AzimuthDegrees,false);
                }
                foreach(var opening in model.Openings)
                {
                    if(opening.ZoneId!=zone.ZoneId || opening.AreaM2<=1e-9)continue;
                    BoundaryRecord? host=null;
                    foreach(var candidate in model.Boundaries)
                        if(candidate.BoundaryId==opening.HostBoundaryId){host=candidate;break;}
                    if(host is null || host.Condition!=BoundaryConditionKind.Outdoors
                        || host.ThermalTreatment!=ThermalBoundaryTreatment.External)continue;
                    var ov=resolved.ConstructionContext.WindowOverride(opening.OpeningId);
                    var physical=ov?.FixedShadingGeometry
                        .Where(x=>(string.Equals(x.Kind,"Overhang",StringComparison.OrdinalIgnoreCase)
                            || string.Equals(x.Kind,"SideFin",StringComparison.OrdinalIgnoreCase))
                            && x.ProjectionMetres is >1e-9)
                        .ToArray() ?? Array.Empty<EawWindowFixedShadingGeometry>();
                    TrackHourlyOrientation(orientationByKey,opening.TiltDegrees,opening.AzimuthDegrees,
                        physical.Length>0);
                    if(physical.Length==0)continue;
                    if(opening.HeightM is not >1e-9)
                        throw new InvalidOperationException($"Opening '{opening.OpeningId}' has fixed parametric shading geometry but no resolved HeightM for hourly solar masking.");
                    var height=opening.HeightM.Value;
                    var width=opening.WidthM is >1e-9 ? opening.WidthM.Value : opening.AreaM2/height;
                    if(!(width>1e-9) || !double.IsFinite(width))
                        throw new InvalidOperationException($"Opening '{opening.OpeningId}' has fixed parametric shading geometry but no resolvable WidthM for hourly solar masking.");
                    var signature=string.Join(";",physical.Select(x=>$"{x.ElementId}:{x.Kind}:{x.Side}:{x.ProjectionMetres:R}:{x.OffsetMetres:R}:{x.Extension1Metres:R}:{x.Extension2Metres:R}:{x.WidthMetres:R}:{x.HeightMetres:R}"));
                    var surfaceId=string.IsNullOrWhiteSpace(opening.SurfaceElementId)?opening.OpeningId:opening.SurfaceElementId;
                    var key=$"WINSH:{surfaceId}:{signature}";
                    shadedWindows.Add((opening,width,height,physical,key,
                        OrientationId(opening.TiltDegrees,opening.AzimuthDegrees)));
                }
            }
        }
        // External fields bypass ALL ISO-52010 orientation fluxes; one horizontal
        // orientation is nevertheless required for daylight/solar-position control.
        var keys=orientationByKey.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        var orientations=new EpbSolarSurfaceOrientation[keys.Length==0?1:keys.Length];
        var splitFlags=new bool[orientations.Length];
        var indexByKey=new Dictionary<string,int>(StringComparer.Ordinal);
        for(var i=0;i<keys.Length;++i)
        {
            var candidate=orientationByKey[keys[i]];
            orientations[i]=EpbSolarSurfaceOrientation.FromNorthClockwise(
                Math.Clamp(candidate.Tilt,0d,180d),candidate.Azimuth);
            splitFlags[i]=candidate.Split;
            indexByKey.Add(keys[i],i);
        }
        if(keys.Length==0)orientations[0]=EpbSolarSurfaceOrientation.FromNorthClockwise(0d,0d);

        using var profile=EpbExecutionProfiler.Measure("Materializer.ISO52010SharedSkyHourlyBatch");
        var batch=Iso52010Calculator.CalculateHourlySharedSky(climate,orientations,splitFlags);
        EpbExecutionProfiler.Count("solar.iso52010_shared_sky_batch_calls");
        EpbExecutionProfiler.Count("solar.iso52010_shared_sky_orientations",keys.Length);
        EpbExecutionProfiler.Count("solar.iso52010_shared_sky_split_orientations",splitFlags.Count(x=>x));
        EpbExecutionProfiler.Gauge("solar.iso52010_shared_sky_hours",climate.Samples.Count);
        for(var i=0;i<keys.Length;++i)
            solarCache[keys[i]]=PrependSolarInitialization(batch.Total[i],initialization);

        foreach(var entry in shadedWindows)
        {
            if(solarCache.ContainsKey(entry.Key))continue;
            var idx=indexByKey[entry.OrientationKey];
            var beams=batch.TotalDirect[idx] ?? throw new InvalidOperationException("Shaded opening missing direct ISO52010 flux.");
            var diffuse=batch.TotalDiffuse[idx] ?? throw new InvalidOperationException("Shaded opening missing diffuse ISO52010 flux.");
            var surface=orientations[idx];
            var shaded=new double[batch.SolarPosition.Length];
            for(var i=0;i<shaded.Length;++i)
            {
                var sun=batch.SolarPosition[i];
                var factor=1d;
                if(entry.Opening.TiltDegrees is >=75d and <=105d
                    && sun.SolarAltitudeDeg>0d
                    && Iso52010Equations.IncidenceAngleDeg(sun.SolarDeclinationDeg,
                        climate.LatitudeDeg,surface.TiltFromHorizontalDeg,
                        surface.AzimuthFromSouthEastPositiveDeg,sun.SolarHourAngleDeg)<90d)
                    factor=FiniteFixedShadingSunlitFraction(entry.Opening,entry.Width,entry.Height,
                        entry.Geometry,sun);
                shaded[i]=Math.Max(0d,diffuse[i]+beams[i]*factor);
            }
            solarCache.Add(entry.Key,PrependSolarInitialization(shaded,initialization));
        }
        EpbExecutionProfiler.Count("solar.iso52010_shared_sky_fixed_shaded_windows",shadedWindows.Count);
        diagnostics.Add($"HOURLY_SOLAR_SHARED_SKY_BATCH:exact_orientations={keys.Length}:shaded_windows={shadedWindows.Count}:climate_hours={climate.Samples.Count}:initialization={initialization}");
        var heights=PrependSolarInitialization(batch.SolarPosition.Select(x=>x.SolarAltitudeDeg).ToArray(),initialization);
        var azimuths=PrependSolarInitialization(batch.SolarPosition.Select(x=>x.SolarAzimuthDeg).ToArray(),initialization);
        return (heights,azimuths);
    }

    private static void TrackHourlyOrientation(
        Dictionary<string,(double Tilt,double Azimuth,bool Split)> map,
        double tilt,double azimuth,bool split)
    {
        var key=OrientationId(tilt,azimuth);
        if(map.TryGetValue(key,out var old))
        {
            // Preserve the former first-entry orientation ID reuse. Additional need for
            // direct/diffuse must not be discarded when a later window is shaded.
            if(split&&!old.Split)map[key]=(old.Tilt,old.Azimuth,true);
        }
        else map.Add(key,(tilt,azimuth,split));
    }

    private static T[] PrependSolarInitialization<T>(T[] source,int initialization)
    {
        if(initialization==0)return source;
        if(initialization<0||initialization>source.Length)
            throw new InvalidOperationException($"Solar initialization {initialization} exceeds available climate samples {source.Length}.");
        var prepared=new T[source.Length+initialization];
        Array.Copy(source,source.Length-initialization,prepared,0,initialization);
        Array.Copy(source,0,prepared,initialization,source.Length);
        return prepared;
    }

    private static IReadOnlyList<double> PrepareSolarHeightSeries(EpbClimateDataset climate,int initializationHours)
    {
        var horizontal=Iso52010Calculator.Calculate(climate,EpbSolarSurfaceOrientation.FromNorthClockwise(0,0),Iso52010ChoiceSet.AnnexBDefault)
            .Hourly.Select(x=>x.SolarPosition.SolarAltitudeDeg).ToArray();
        if(initializationHours<=0)return horizontal;
        if(initializationHours>horizontal.Length)throw new InvalidOperationException($"Solar-height initialization {initializationHours} exceeds climate series length {horizontal.Length}.");
        return horizontal.Skip(horizontal.Length-initializationHours).Concat(horizontal).ToArray();
    }

    private static IReadOnlyList<double?> PrepareSolarAzimuthSeries(EpbClimateDataset climate,int initializationHours)
    {
        var horizontal=Iso52010Calculator.Calculate(climate,EpbSolarSurfaceOrientation.FromNorthClockwise(0,0),Iso52010ChoiceSet.AnnexBDefault)
            .Hourly.Select(x=>x.SolarPosition.SolarAzimuthDeg).ToArray();
        if(initializationHours<=0)return horizontal;
        if(initializationHours>horizontal.Length)throw new InvalidOperationException($"Solar-azimuth initialization {initializationHours} exceeds climate series length {horizontal.Length}.");
        return horizontal.Skip(horizontal.Length-initializationHours).Concat(horizontal).ToArray();
    }

    private static (IReadOnlyList<EpbWeatherSample> Samples,int Init,int Annual) PrepareSamples(EpbClimateDataset climate)
    {
        var source=climate.Samples;
        if(source.Count is 8760 or 8784)
        {
            var init=Math.Min(DefaultInitializationHours,source.Count);
            return (source.Skip(source.Count-init).Concat(source).ToArray(),init,source.Count);
        }
        return (source.ToArray(),0,source.Count);
    }

    private static Iso52016ElementInput BuildOpaqueExteriorLegacy(EawResolvedEpbModel r,BoundaryRecord b,Dictionary<string,IReadOnlyList<double>> solar,IReadOnlyList<EpbWeatherSample> prepared)
    {
        var role=EawResolvedEpbModelMaterializer.ResolveRole(b);var a=Assigned(r.ConstructionContext,role,b.BoundaryId);var row=Audit(r.ConstructionContext,role);
        if(role is not (EawConstructionRole.ExternalWall or EawConstructionRole.Roof or EawConstructionRole.FloorOverOutdoorAir))
            throw new InvalidOperationException($"Legacy outdoor boundary {b.BoundaryId} resolves to unsupported exterior role {role}.");
        var orientation=OrientationId(b.TiltDegrees,b.AzimuthDegrees);
        EnsureSolar(r.Climate,prepared,b.TiltDegrees,b.AzimuthDegrees,orientation,solar);
        var perf=a.ThermalPerformance.For(ConstructionAssignmentMaterializer.DirectionFor(role));
        return new($"OP:{b.BoundaryId}",Iso52016ElementKind.OpaqueExterior,b.NetOpaqueAreaM2,perf.ComponentResistanceSquareMetreKelvinPerWatt,null,
            (a.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin ?? (a.Construction is not null ? ConstructionAssignmentMaterializer.ArealHeatCapacity(a.Construction) : throw new InvalidOperationException($"{a.ShortName} has no resolved areal heat capacity."))),a.MassDistributionClass,a.SolarAbsorptance,0,
            Hci(row),Hri(row),Hce(row),Hre(row),row.SkyViewFactor??ConstructionAssignmentMaterializer.DefaultSkyViewFactor(role),orientation,Source:a.Source);
    }

    private static Iso52016ElementInput BuildOpaqueExterior(EawResolvedEpbModel r,BoundaryRecord b,SurfaceElementRecord element,Dictionary<string,IReadOnlyList<double>> solar,IReadOnlyList<EpbWeatherSample> prepared,EawIncidentSolarField? externalSolar)
    {
        var role=ResolveExteriorRole(element);var a=Assigned(r.ConstructionContext,role,b.BoundaryId);var row=Audit(r.ConstructionContext,role);
        var orientation=EnsureSolarForSurface(r.Climate,prepared,element.SurfaceElementId,element.TiltDegrees,element.AzimuthDegrees,solar,externalSolar);
        var perf=a.ThermalPerformance.For(ConstructionAssignmentMaterializer.DirectionFor(role));
        return new($"OP:{element.SurfaceElementId}",Iso52016ElementKind.OpaqueExterior,element.AreaM2,perf.ComponentResistanceSquareMetreKelvinPerWatt,null,
            (a.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin ?? (a.Construction is not null ? ConstructionAssignmentMaterializer.ArealHeatCapacity(a.Construction) : throw new InvalidOperationException($"{a.ShortName} has no resolved areal heat capacity."))),a.MassDistributionClass,a.SolarAbsorptance,0,
            Hci(row),Hri(row),Hce(row),Hre(row),row.SkyViewFactor??ConstructionAssignmentMaterializer.DefaultSkyViewFactor(role),orientation,Source:a.Source);
    }

    private static Iso52016ElementInput BuildInterzone(EawResolvedEpbModel r,BoundaryRecord b)
    {
        var role=EawResolvedEpbModelMaterializer.ResolveRole(b);var a=Assigned(r.ConstructionContext,role,b.BoundaryId);var row=Audit(r.ConstructionContext,role);
        var perf=a.ThermalPerformance.For(ConstructionAssignmentMaterializer.DirectionFor(role));
        return new($"IZ:{b.BoundaryId}",Iso52016ElementKind.OpaqueInterzone,b.NetOpaqueAreaM2,perf.ComponentResistanceSquareMetreKelvinPerWatt,null,
            (a.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin ?? (a.Construction is not null ? ConstructionAssignmentMaterializer.ArealHeatCapacity(a.Construction) : throw new InvalidOperationException($"{a.ShortName} has no resolved areal heat capacity."))),a.MassDistributionClass,0,0,Hci(row),Hri(row),Hci(row),Hri(row),0,"INTERZONE",Source:a.Source);
    }

    private static Iso52016ElementInput BuildGround(EawResolvedEpbModel r,BoundaryRecord b)
    {
        var role=EawResolvedEpbModelMaterializer.ResolveRole(b);var a=Assigned(r.ConstructionContext,role,b.BoundaryId);var row=Audit(r.ConstructionContext,role);
        var ground=r.GroundContext ?? throw new InvalidOperationException($"Ground boundary {b.BoundaryId} requires Ground Audit for strict ISO 52016 hourly materialization.");
        var c=ground.Cases.FirstOrDefault(x=>x.Region.GroundBoundaryIds.Contains(b.BoundaryId,StringComparer.Ordinal))
            ?? throw new InvalidOperationException($"Ground Audit has no case owning boundary {b.BoundaryId}.");
        var h=c.HourlyHandoff;if(!h.Ready||h.MonthlyVirtualGroundTemperaturesCelsius is null)throw new InvalidOperationException($"Ground hourly handoff for {b.BoundaryId} is not ready: {string.Join("; ",h.Diagnostics)}");
        var perf=a.ThermalPerformance.For(ConstructionAssignmentMaterializer.DirectionFor(role));
        var rc=h.EffectiveFloorResistanceSquareMetreKelvinPerWatt??perf.ComponentResistanceSquareMetreKelvinPerWatt;
        return new($"GR:{b.BoundaryId}",Iso52016ElementKind.StrictGround,b.NetOpaqueAreaM2,rc,null,(a.ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin ?? (a.Construction is not null ? ConstructionAssignmentMaterializer.ArealHeatCapacity(a.Construction) : throw new InvalidOperationException($"{a.ShortName} has no resolved areal heat capacity."))),a.MassDistributionClass,0,0,
            Hci(row),Hri(row),0,0,0,"GROUND",h.VirtualLayerResistanceSquareMetreKelvinPerWatt,h.GroundHalfMetreResistanceSquareMetreKelvinPerWatt,h.GroundHalfMetreArealHeatCapacityJoulesPerSquareMetreKelvin,h.MonthlyVirtualGroundTemperaturesCelsius,a.Source);
    }

    private static Iso52016ElementInput BuildWindow(EawResolvedEpbModel r,OpeningRecord o,Dictionary<string,IReadOnlyList<double>> solar,IReadOnlyList<EpbWeatherSample> prepared,EawIncidentSolarField? externalSolar)
    {
        var w=r.ConstructionContext.ResolveWindow(o.OpeningId);
        var windowOverride=r.ConstructionContext.WindowOverride(o.OpeningId);
        var surfaceId=string.IsNullOrWhiteSpace(o.SurfaceElementId)?o.OpeningId:o.SurfaceElementId;
        var orientation=EnsureSolarForWindow(r.Climate,prepared,o,surfaceId,windowOverride,solar,externalSolar);
        const double hci=2.5,hri=5.13,hce=20,hre=4.14;
        // The ordinary Solar Protection contract owns B 8110 monthly product/control semantics and may also
        // request the small EAW direct-hourly controller. In either case the base ISO 52016-1 element remains
        // the OPEN glazing state. A one-hour interactive state owner applies active gTot only when the direct
        // controller closes the protection; explicit Stage-E / ISO 52016-3 control supersedes that simplified
        // owner and supplies its own physical-state catalog.
        var hasMonthlyProtection=windowOverride?.ActivatedSolarEnergyTransmittance is { } &&
            !string.Equals(windowOverride.SolarProtectionControl,"NONE",StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(windowOverride.SolarProtectionType,"NONE",StringComparison.OrdinalIgnoreCase);
        var source=hasMonthlyProtection
            ? w.Source with
            {
                Note=string.Join("; ",new[]
                {
                    w.Source.Note,
                    $"SOLAR_PROTECTION_MONTHLY_ACTIVE_STATE:{windowOverride!.SolarProtectionType}:{windowOverride.SolarProtectionControl}:gTot={windowOverride.ActivatedSolarEnergyTransmittance!.Value:R}; HOURLY_BASE_STATE=OPEN; HOURLY_SIMPLE_CONTROL={EawSimpleSolarProtectionReferenceControl.Normalize(windowOverride.SolarProtectionHourlyControl)}; STAGE_E_OVERRIDES_SIMPLE_CONTROL"
                }.Where(x=>!string.IsNullOrWhiteSpace(x)))
            }
            : w.Source;
        return new Iso52016ElementInput($"WIN:{o.OpeningId}",Iso52016ElementKind.TransparentExterior,o.AreaM2,null,w.ThermalPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin,0,Iso52016MassDistributionClass.D,0,w.SolarEnergyTransmittance,hci,hri,hce,hre,.5,orientation,Source:source)
        {
            DaylightTransmittance=w.VisibleTransmittance,
        };
    }

    private static EawConstructionRole ResolveExteriorRole(SurfaceElementRecord element) => element.Kind switch
    {
        SurfaceElementKind.OpaqueWall => EawConstructionRole.ExternalWall,
        SurfaceElementKind.OpaqueRoof => EawConstructionRole.Roof,
        SurfaceElementKind.OpaqueFloor => EawConstructionRole.FloorOverOutdoorAir,
        _ => throw new InvalidOperationException($"Surface element {element.SurfaceElementId} kind {element.Kind} is not an exterior opaque ISO 52016 role."),
    };

    private static string EnsureSolarForWindow(
        EpbClimateDataset climate,IReadOnlyList<EpbWeatherSample> prepared,OpeningRecord opening,string surfaceElementId,
        EawWindowEnvelopeOverride? windowOverride,Dictionary<string,IReadOnlyList<double>> cache,EawIncidentSolarField? externalSolar)
    {
        // External raytracing owns geometric obstruction whenever its manifest says so. Never shade twice.
        if(externalSolar is not null)
            return EnsureSolarForSurface(climate,prepared,surfaceElementId,opening.TiltDegrees,opening.AzimuthDegrees,cache,externalSolar);

        var physical = windowOverride?.FixedShadingGeometry
            .Where(x => (string.Equals(x.Kind,"Overhang",StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(x.Kind,"SideFin",StringComparison.OrdinalIgnoreCase)) &&
                        x.ProjectionMetres is >1e-9)
            .ToArray() ?? Array.Empty<EawWindowFixedShadingGeometry>();
        if(physical.Length==0)
        {
            var orientation=OrientationId(opening.TiltDegrees,opening.AzimuthDegrees);
            EnsureSolar(climate,prepared,opening.TiltDegrees,opening.AzimuthDegrees,orientation,cache);
            return orientation;
        }
        if(opening.HeightM is not >1e-9)
            throw new InvalidOperationException($"Opening '{opening.OpeningId}' has fixed parametric shading geometry but no resolved HeightM for hourly solar masking.");
        var height=opening.HeightM.Value;
        var width=opening.WidthM is >1e-9 ? opening.WidthM.Value : opening.AreaM2/height;
        if(!(width>1e-9) || !double.IsFinite(width))
            throw new InvalidOperationException($"Opening '{opening.OpeningId}' has fixed parametric shading geometry but no resolvable WidthM for hourly solar masking.");

        var signature=string.Join(";",physical.Select(x=>$"{x.ElementId}:{x.Kind}:{x.Side}:{x.ProjectionMetres:R}:{x.OffsetMetres:R}:{x.Extension1Metres:R}:{x.Extension2Metres:R}:{x.WidthMetres:R}:{x.HeightMetres:R}"));
        var id=$"WINSH:{surfaceElementId}:{signature}";
        if(cache.ContainsKey(id)){EpbExecutionProfiler.Count("solar.shading_cache_hit");return id;}
        EpbExecutionProfiler.Count("solar.shading_cache_miss");
        EpbExecutionProfiler.Count("solar.iso52010_shared_sky_shading_fallback");
        using var shadedProfile=EpbExecutionProfiler.Measure("Solar.FixedShadingTransposition",true);
        var surface=EpbSolarSurfaceOrientation.FromNorthClockwise(Math.Clamp(opening.TiltDegrees,0,180),opening.AzimuthDegrees);
        var hourly=Iso52010Calculator.Calculate(climate,surface,Iso52010ChoiceSet.AnnexBDefault).Hourly;
        var shaded=new double[hourly.Count];
        for(var i=0;i<hourly.Count;i++)
        {
            var h=hourly[i];
            var directFactor=1d;
            // Parametric Overhang/SideFin authoring is defined in the local plane of facade windows.
            // For vertical/near-vertical windows, project each finite plate onto the glazing plane along
            // the actual solar ray. This makes left/right overhang extensions and side-fin top/bottom
            // extensions physically active. Diffuse sky irradiance remains unmodified until a validated
            // diffuse-view-factor method is introduced; only direct+circumsolar ownership is masked here.
            if(opening.TiltDegrees is >=75d and <=105d && h.SolarPosition.SolarAltitudeDeg>0d && h.SolarPosition.IncidenceAngleDeg<90d)
            {
                directFactor=FiniteFixedShadingSunlitFraction(opening,width,height,physical,h.SolarPosition);
            }
            shaded[i]=Math.Max(0d,h.TotalDiffuseIrradianceWm2+h.TotalDirectIrradianceWm2*directFactor);
        }
        if(prepared.Count==climate.Samples.Count)cache[id]=shaded;
        else
        {
            var init=prepared.Count-climate.Samples.Count;
            cache[id]=shaded.Skip(shaded.Length-init).Concat(shaded).ToArray();
        }
        return id;
    }

    private static double FiniteFixedShadingSunlitFraction(
        OpeningRecord opening,double width,double height,IReadOnlyList<EawWindowFixedShadingGeometry> elements,Iso52010SolarPosition solar)
    {
        if(solar.SolarAzimuthDeg is not { } isoAzimuth || !double.IsFinite(isoAzimuth)) return 1d;
        var solarNorthClockwise=NormalizeNorthClockwise(180d-isoAzimuth);
        var delta=NormalizeSignedDegrees(solarNorthClockwise-opening.AzimuthDegrees)*Math.PI/180d;
        var altitude=solar.SolarAltitudeDeg*Math.PI/180d;
        var cosAlt=Math.Cos(altitude);
        var sx=-cosAlt*Math.Sin(delta); // window-local horizontal axis used by the Rhino preview
        var sy=Math.Sin(altitude);      // window-local vertical axis
        var sz=cosAlt*Math.Cos(delta); // outward normal component
        if(!(sz>1e-9)) return 1d;

        var x0=-width/2d; var x1=width/2d; var y0=-height/2d; var y1=height/2d;
        var windowArea=width*height;
        var factor=1d;
        foreach(var element in elements)
        {
            var depth=element.ProjectionMetres??0d;
            if(!(depth>1e-9))continue;
            if(string.Equals(element.Kind,"Overhang",StringComparison.OrdinalIgnoreCase))
            {
                var y=y1+Math.Max(0d,element.OffsetMetres??0d);
                var left=x0-Math.Max(0d,element.Extension1Metres??0d);
                var right=x1+Math.Max(0d,element.Extension2Metres??0d);
                var polygon=new[]{
                    new ShadePoint(left,y),new ShadePoint(right,y),
                    ProjectToWindow(right,y,depth,sx,sy,sz),ProjectToWindow(left,y,depth,sx,sy,sz)};
                factor*=1d-Math.Clamp(ClippedPolygonArea(polygon,x0,x1,y0,y1)/windowArea,0d,1d);
            }
            else if(string.Equals(element.Kind,"SideFin",StringComparison.OrdinalIgnoreCase))
            {
                var side=(element.Side??"LEFT").Trim().ToUpperInvariant();
                var lo=y0-Math.Max(0d,element.Extension2Metres??0d);
                var hi=y1+Math.Max(0d,element.Extension1Metres??0d);
                void Apply(bool right)
                {
                    var x=right?x1+Math.Max(0d,element.OffsetMetres??0d):x0-Math.Max(0d,element.OffsetMetres??0d);
                    var polygon=new[]{
                        new ShadePoint(x,lo),new ShadePoint(x,hi),
                        ProjectToWindow(x,hi,depth,sx,sy,sz),ProjectToWindow(x,lo,depth,sx,sy,sz)};
                    factor*=1d-Math.Clamp(ClippedPolygonArea(polygon,x0,x1,y0,y1)/windowArea,0d,1d);
                }
                if(side is "LEFT+RIGHT" or "BOTH"){Apply(false);Apply(true);}else Apply(side=="RIGHT");
            }
        }
        return Math.Clamp(factor,0d,1d);
    }

    private readonly record struct ShadePoint(double X,double Y);

    private static ShadePoint ProjectToWindow(double x,double y,double z,double sx,double sy,double sz) =>
        new(x-z*sx/sz,y-z*sy/sz);

    private static double ClippedPolygonArea(IReadOnlyList<ShadePoint> polygon,double x0,double x1,double y0,double y1)
    {
        var p=polygon.ToList();
        p=Clip(p,q=>q.X>=x0,(a,b)=>IntersectVertical(a,b,x0));
        p=Clip(p,q=>q.X<=x1,(a,b)=>IntersectVertical(a,b,x1));
        p=Clip(p,q=>q.Y>=y0,(a,b)=>IntersectHorizontal(a,b,y0));
        p=Clip(p,q=>q.Y<=y1,(a,b)=>IntersectHorizontal(a,b,y1));
        if(p.Count<3)return 0d;
        var area=0d;for(var i=0;i<p.Count;i++){var a=p[i];var b=p[(i+1)%p.Count];area+=a.X*b.Y-b.X*a.Y;}
        return Math.Abs(area)*.5d;

        static List<ShadePoint> Clip(List<ShadePoint> input,Func<ShadePoint,bool> inside,Func<ShadePoint,ShadePoint,ShadePoint> intersect)
        {
            var output=new List<ShadePoint>();if(input.Count==0)return output;var previous=input[^1];var prevInside=inside(previous);
            foreach(var current in input){var curInside=inside(current);if(curInside){if(!prevInside)output.Add(intersect(previous,current));output.Add(current);}else if(prevInside)output.Add(intersect(previous,current));previous=current;prevInside=curInside;}return output;
        }
        static ShadePoint IntersectVertical(ShadePoint a,ShadePoint b,double x){var dx=b.X-a.X;if(Math.Abs(dx)<1e-12)return new(x,a.Y);var t=(x-a.X)/dx;return new(x,a.Y+t*(b.Y-a.Y));}
        static ShadePoint IntersectHorizontal(ShadePoint a,ShadePoint b,double y){var dy=b.Y-a.Y;if(Math.Abs(dy)<1e-12)return new(a.X,y);var t=(y-a.Y)/dy;return new(a.X+t*(b.X-a.X),y);}
    }

    private static double NormalizeNorthClockwise(double value){value%=360d;if(value<0d)value+=360d;return value;}
    private static double NormalizeSignedDegrees(double value){value%=360d;if(value>180d)value-=360d;if(value<=-180d)value+=360d;return value;}

    private static string EnsureSolarForSurface(EpbClimateDataset climate,IReadOnlyList<EpbWeatherSample> prepared,string surfaceElementId,double tilt,double azimuth,Dictionary<string,IReadOnlyList<double>> cache,EawIncidentSolarField? externalSolar)
    {
        if(externalSolar is null)
        {
            var orientation=OrientationId(tilt,azimuth);
            EnsureSolar(climate,prepared,tilt,azimuth,orientation,cache);
            return orientation;
        }
        var key="EXT:"+surfaceElementId;
        if(cache.ContainsKey(key))return key;
        var source=externalSolar.Require(surfaceElementId).TotalIncidentWattsPerSquareMetre;
        var annual=source.ToArray();
        var init=prepared.Count-climate.Samples.Count;
        cache[key]=init<=0?annual:annual.Skip(annual.Length-init).Concat(annual).ToArray();
        return key;
    }

    private static void ValidateIncidentSolarField(EawResolvedEpbModel resolved,EawIncidentSolarField? field)
    {
        if(field is null)return;
        if(!field.IsReady)throw new InvalidOperationException("External incident solar field is not ready: "+string.Join("; ",field.Diagnostics));
        if(!string.Equals(field.ModelId,resolved.ModelId,StringComparison.Ordinal))
            throw new InvalidOperationException($"External solar ModelId '{field.ModelId}' does not match resolved EPB ModelId '{resolved.ModelId}'.");
        var expectedClimate=EawExternalSolarIrradianceImporter.ClimateFingerprint(resolved.Climate);
        if(!string.Equals(field.ClimateFingerprint,expectedClimate,StringComparison.Ordinal))
            throw new InvalidOperationException("External solar climate/time-basis fingerprint does not match the connected resolved climate.");
        if(field.AnnualSampleCount!=resolved.Climate.Samples.Count)
            throw new InvalidOperationException($"External solar field has {field.AnnualSampleCount} annual samples; resolved climate has {resolved.Climate.Samples.Count}.");

        var exteriorOpaqueBoundaries=resolved.BuildingModel.Boundaries
            .Where(b=>b.Condition==BoundaryConditionKind.Outdoors && b.ThermalTreatment==ThermalBoundaryTreatment.External && b.NetOpaqueAreaM2>1e-9)
            .ToArray();
        var coveredBoundaryIds=resolved.BuildingModel.SurfaceElements
            .Where(e=>e.Condition==BoundaryConditionKind.Outdoors && e.AreaM2>1e-9
                && e.Kind is SurfaceElementKind.OpaqueWall or SurfaceElementKind.OpaqueRoof or SurfaceElementKind.OpaqueFloor)
            .Select(e=>e.ParentBoundaryId)
            .ToHashSet(StringComparer.Ordinal);
        var legacyOpaque=exteriorOpaqueBoundaries.Where(b=>!coveredBoundaryIds.Contains(b.BoundaryId)).Select(b=>b.BoundaryId).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if(legacyOpaque.Length>0)
            throw new InvalidOperationException("External Raytracing requires stable exterior SurfaceElementIds; legacy outdoor boundaries without surface elements: "+string.Join(", ",legacyOpaque));

        var required=new HashSet<string>(StringComparer.Ordinal);
        foreach(var e in resolved.BuildingModel.SurfaceElements.Where(e=>e.Condition==BoundaryConditionKind.Outdoors && e.AreaM2>1e-9
                    && e.Kind is SurfaceElementKind.OpaqueWall or SurfaceElementKind.OpaqueRoof or SurfaceElementKind.OpaqueFloor))
            required.Add(e.SurfaceElementId);
        foreach(var o in resolved.BuildingModel.Openings.Where(o=>o.AreaM2>1e-9))
        {
            var host=resolved.BuildingModel.Boundaries.FirstOrDefault(b=>b.BoundaryId==o.HostBoundaryId);
            if(host?.Condition==BoundaryConditionKind.Outdoors && host.ThermalTreatment==ThermalBoundaryTreatment.External)
                required.Add(string.IsNullOrWhiteSpace(o.SurfaceElementId)?o.OpeningId:o.SurfaceElementId);
        }
        var missing=required.Where(x=>!field.BySurfaceElementId.ContainsKey(x)).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if(missing.Length>0)throw new InvalidOperationException("External solar field is incomplete; missing SurfaceElementId series: "+string.Join(", ",missing));
        var stale=field.BySurfaceElementId.Keys.Where(x=>!required.Contains(x)).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if(stale.Length>0)throw new InvalidOperationException("External solar field contains stale/unknown SurfaceElementId series: "+string.Join(", ",stale));
        foreach(var id in required)field.BySurfaceElementId[id].Validate(resolved.Climate.Samples.Count);
    }

    private static void EnsureSolar(EpbClimateDataset climate,IReadOnlyList<EpbWeatherSample> prepared,double tilt,double azimuth,string id,Dictionary<string,IReadOnlyList<double>> cache)
    {
        if(cache.ContainsKey(id)){EpbExecutionProfiler.Count("solar.iso52010_cache_hit");return;}
        EpbExecutionProfiler.Count("solar.iso52010_cache_miss");
        EpbExecutionProfiler.Count("solar.iso52010_shared_sky_orientation_fallback");
        using var solarProfile=EpbExecutionProfiler.Measure("Solar.ISO52010Transposition",true);
        var original=Iso52010Calculator.Calculate(climate,EpbSolarSurfaceOrientation.FromNorthClockwise(Math.Clamp(tilt,0,180),azimuth),Iso52010ChoiceSet.AnnexBDefault).Hourly.Select(x=>x.TotalHemisphericalIrradianceWm2).ToArray();
        if(prepared.Count==climate.Samples.Count){cache[id]=original;return;}
        var init=prepared.Count-climate.Samples.Count;cache[id]=original.Skip(original.Length-init).Concat(original).ToArray();
    }

    private static EawAssignedOpaqueConstruction Assigned(EawConstructionAssignment c,EawConstructionRole role,string entity)
        =>c.ResolveOpaque(role,entity);
    private static EawConstructionAuditRow Audit(EawConstructionAssignment c,EawConstructionRole role)
        =>c.Summary.FirstOrDefault(x=>x.Role==role)??throw new InvalidOperationException($"Construction audit row for role {role} is missing.");
    private static double Hci(EawConstructionAuditRow r)=>r.InternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin??2.5;
    private static double Hri(EawConstructionAuditRow r)=>r.InternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin??5.13;
    private static double Hce(EawConstructionAuditRow r)=>Math.Max(0.1,r.ExternalConvectiveHeatTransferCoefficientWattsPerSquareMetreKelvin??20);
    private static double Hre(EawConstructionAuditRow r)=>Math.Max(0,r.ExternalRadiativeHeatTransferCoefficientWattsPerSquareMetreKelvin??4.14);
    private static string OrientationId(double tilt,double azimuth)=>$"T{tilt.ToString("R",CultureInfo.InvariantCulture)}_A{azimuth.ToString("R",CultureInfo.InvariantCulture)}";
    private static int AggregationMonth(DateTimeOffset timestamp,EpbWeatherTimestampMeaning? meaning)=>meaning is EpbWeatherTimestampMeaning.IntervalEnd or EpbWeatherTimestampMeaning.HourNumberEnd?timestamp.AddTicks(-1).Month:timestamp.Month;

    private static double ThermalBridgeForZone(EawConstructionAssignment c,string zoneId,int zoneCount,List<string> diagnostics)
    {
        // Stage C ownership rule: ZoneIds describe topology/ownership, while ZoneAllocations carry the
        // numerical W/K split. A bridge that references several zones is never duplicated into each zone.
        // No ISO/ÖNORM source in the integrated corpus prescribes such a redistribution, so ambiguous
        // multi-zone numerical ownership fails closed instead of being guessed.
        double h=0;
        foreach(var x in c.LinearThermalBridges)
        {
            if(x.ResolvedZoneAllocations.Count>0)
            {
                h+=x.ResolvedZoneAllocations.Where(a=>string.Equals(a.ZoneId,zoneId,StringComparison.Ordinal)).Sum(a=>a.ConductanceWattsPerKelvin);
                continue;
            }
            if(x.ResolvedZoneIds.Count==1 && string.Equals(x.ResolvedZoneIds[0],zoneId,StringComparison.Ordinal))
                h+=x.Performance.ConductanceWattsPerKelvin;
            else if(x.ResolvedZoneIds.Count==0&&zoneCount==1)
                h+=x.Performance.ConductanceWattsPerKelvin;
            else if(x.ResolvedZoneIds.Count!=1)
                diagnostics.Add($"ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_REQUIRED:{x.JunctionId??x.Performance.BridgeId}");
        }
        foreach(var x in c.PointThermalBridges)
        {
            if(x.ResolvedZoneAllocations.Count>0)
            {
                h+=x.ResolvedZoneAllocations.Where(a=>string.Equals(a.ZoneId,zoneId,StringComparison.Ordinal)).Sum(a=>a.ConductanceWattsPerKelvin);
                continue;
            }
            if(x.ResolvedZoneIds.Count==1 && string.Equals(x.ResolvedZoneIds[0],zoneId,StringComparison.Ordinal))
                h+=x.Performance.PointThermalTransmittanceWattsPerKelvin;
            else if(x.ResolvedZoneIds.Count==0&&zoneCount==1)
                h+=x.Performance.PointThermalTransmittanceWattsPerKelvin;
            else if(x.ResolvedZoneIds.Count!=1)
                diagnostics.Add($"ERROR:THERMAL_BRIDGE_ZONE_ALLOCATION_REQUIRED:{x.Performance.BridgeId}");
        }
        return h;
    }
}

/// <summary>Frozen, external source-confirmed AVAILABLE terminal capacity, aligned with the
/// entire prepared ISO time axis (including initialization). These are deliverable
/// terminal W, never nominal radiator output, generator nameplate or boiler request.</summary>
public sealed record EawHourlyEmitterCapacitySchedule(string ZoneId, string Source,
    IReadOnlyList<double> AvailableHeatingWatts, IReadOnlyList<double> AvailableCoolingWatts);

/// <summary>Accepted same-hour work-plane daylight/lighting signal, immutable evidence.
/// ISO 52016-3 Eq.(2)/(4) is a simplified controller signal, NOT detailed EN15193 Annex F9.</summary>
public sealed record EawLightingDeskHourResult(
    int HourIndex, double DaylightLux, double ArtificialLux, double TargetLux,
    double VisibleTransmittance, double ElectricalOperationFraction, bool On,
    string MethodQualification);

public sealed record EawIso52016HourlyExecutionResult(EpbThermalBalanceResult ThermalBalance,EawHourlyTraceHandle? TraceHandle)
{
    /// <summary>Per-step signed UNCONSTRAINED load on the same evolving thermal state.
    /// Positive heating, negative cooling. Not the ideal-load BASELINE of another pass.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<double>>? RequiredLoadWattsByZoneId { get; init; }

    /// <summary>Physical EN 16798-7 actual-airflow receipts, if explicitly sourced. Full ISO axis including initialization.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>>? PhysicalAirflowByZoneId { get; init; }

    /// <summary>Qualified only for the explicit WP-01.3 R2 coupled route.
    /// Each record is the converged same-hour human heat/moisture/comfort state.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<EawCoupledHumanHourReceipt>>? CoupledHumanByZoneId { get; init; }

    /// <summary>Read-only physical electricity and zone heat transfer. Does NOT post
    /// a competing H5059/H5050 national final-energy transaction.</summary>
    public IReadOnlyDictionary<string,IReadOnlyList<LightingHourResult>>? En15193LightingHoursByZoneId { get; init; }
    public IReadOnlyDictionary<string,double>? En15193AnnualElectricalKwhByZoneId { get; init; }
    public IReadOnlyDictionary<string,IReadOnlyList<EawLightingDeskHourResult?>>? LightingDeskHoursByZoneId { get; init; }

    /// <summary>Read-only accepted global multizone light receipts (including initialization).
    /// Electrical fractions and physical heat are not a second final-energy posting.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string,EawIso52016GlobalNativeControls.LightingHour>>?
        GlobalLightingAcceptedByHour { get; init; }

    /// <summary>Non-additive, physically executed electricity for the global
    /// daylight controller, excluding initialization; NOT an H5059 or H5050
    /// national posting. Rated-power reconciliation remains a separate gate.</summary>
    public IReadOnlyDictionary<string,double>? GlobalLightingAnnualElectricalKwhByZoneId {get;init;}

    /// <summary>Accepted per-window active gTot by zone, not the visible light tau-v.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string,IReadOnlyDictionary<string,double>>>?
        GlobalSolarAcceptedByHour { get; init; }

}


public static class EawIso52016HourlyExecutor
{
    public static EpbThermalBalanceResult Execute(EawIso52016HourlyMaterialization materialization,string profileId="ISO52016",IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls=null,IReadOnlyList<EawAvfControlDefinition>? avfControls=null)
        => ExecuteWithTrace(materialization,profileId,adaptiveControls,avfControls,null).ThermalBalance;

    public static EawIso52016HourlyExecutionResult ExecuteWithTrace(EawIso52016HourlyMaterialization materialization,string profileId="ISO52016",IReadOnlyList<EawAdaptiveControlDefinition>? adaptiveControls=null,IReadOnlyList<EawAvfControlDefinition>? avfControls=null,EawHourlyTraceSettings? traceSettings=null,
        IReadOnlyDictionary<string,EawHourlyEmitterCapacitySchedule>? terminalCapacities=null,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Method1Expanded.Input>>? physicalAirflowByZoneId=null,
        VentilationHourlyCouplingAdapter? nativeAirNetwork=null,
        EawIso7730CouplingSettings? coupledHuman=null,
        EawEn15193HourlySource? nativeEn15193Lighting=null,
        IReadOnlyDictionary<string,EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>? approvedSharedWallLayers=null,
        IEawIso52016StatelessSensiblePreview? independentSensibleFeedback=null,
        Func<IIso52016MultizoneHourSource,IIso52016MultizoneHourSource>? authoritativePlantDecorator=null, bool allowOrdinaryFrozenAirflow=false)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        // WP05-R3 source-qualified opt-in uses the same Eaw materialization and
        // returns the same Calculate thermal-result contract, but refuses all
        // controller/airflow/trace combinations that cannot yet be committed
        // atomically by the common coupled matrix. Legacy multi-zone remains
        // unchanged until these contracts and Stage-C authoring are qualified.
        if(approvedSharedWallLayers is not null)
        {
            if((adaptiveControls?.Count??0)>0 || (avfControls?.Count??0)>0 ||
               traceSettings?.Enabled==true ||
               nativeEn15193Lighting is not null)
                throw new NotSupportedException("WP05-R6-HOLD: advanced lighting/adaptive/trace is not yet transactionally coupled");
            return EawIso52016UnifiedMultizoneDispatcher.Execute(materialization,approvedSharedWallLayers,profileId,nativeAirNetwork,physicalAirflowByZoneId,terminalCapacities,independentSensibleFeedback,coupledHuman,authoritativePlantDecorator,allowOrdinaryFrozenAirflow);
        }
        if(authoritativePlantDecorator is not null)
            throw new NotSupportedException("WP21-R2B-HOLD: physical plant requires the global shared-wall ISO matrix");
        if(independentSensibleFeedback is not null)
            throw new NotSupportedException("WP05-R5-HOLD: global coupled sensible preview requires the physically unique shared-wall matrix route");
        if(!materialization.IsReady)throw new InvalidOperationException("Hourly materialization is not ready: "+string.Join("; ",materialization.Diagnostics));
        var model=materialization.ResolvedModel;var inputs=materialization.InputsByZoneId;var first=inputs.Values.First();var n=first.Boundary.Count;
        if(inputs.Values.Any(x=>x.Boundary.Count!=n||x.InitializationHours!=first.InitializationHours||x.AnnualHours!=first.AnnualHours))throw new InvalidOperationException("All zone hourly inputs must have an identical time basis.");
        if(materialization.PreparedWeatherSamples.Count!=n)throw new InvalidOperationException($"Prepared hourly weather axis has {materialization.PreparedWeatherSamples.Count} rows; solver time basis has {n}.");
        nativeEn15193Lighting?.Validate(materialization);
        if(nativeEn15193Lighting is not null && terminalCapacities is not null)
            throw new InvalidOperationException("WP014-HOLD: physical emitter feedback must be qualified with the lighting time-series contract");
        if(nativeAirNetwork is not null && physicalAirflowByZoneId is not null)
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: two competing mechanical airflow providers");
        if(coupledHuman is not null)
        {
            if(nativeAirNetwork?.ClosedLoop is null)
                throw new InvalidOperationException("WP013-R2-HOLD: dynamic person moisture requires the existing native Stage J2 AHU humidity network; no parallel humidity solver is permitted");
            coupledHuman.Validate(inputs.Keys.ToArray(),n);
            foreach(var z in inputs.Keys)
            {
                var profile=model.OperatingContextByZoneId[z].OperatingProfile;
                if(profile.HumanPhysiology is null || profile.OccupancyAreaM2PerPerson is not >0 ||
                   profile.OccupantsDryGainWm2 is null)
                    throw new InvalidOperationException("WP013-R2-HOLD: SIA physiological profile and original gains required for exclusive replacement: "+z);
            }
        }
        if(physicalAirflowByZoneId is not null)
            En16798Part7Iso52016Coupling.ValidateYear(physicalAirflowByZoneId,
                inputs.Keys.ToArray(), n,
                inputs.ToDictionary(x=>x.Key,x=>x.Value.Boundary.OutdoorAirTemperatureCelsius,StringComparer.Ordinal));
        var physicalReceipts=physicalAirflowByZoneId is null && nativeAirNetwork is null?null:
            inputs.Keys.ToDictionary(z=>z,z=>new En16798Part7Iso52016Coupling.HourBoundary[n],StringComparer.Ordinal);
        // An explicit terminal schedule must cover ALL zones. Otherwise unconstrained
        // fictitious terminals could supply omitted rooms during the physical pass.
        if(terminalCapacities is not null)
        {
            if(terminalCapacities.Count!=inputs.Count || inputs.Keys.Any(k=>!terminalCapacities.ContainsKey(k)))
                throw new InvalidOperationException("EN2-4C1-EXEC-001: full zone coverage required for physical thermal closure.");
            foreach(var (zone,schedule) in terminalCapacities)
            {
                if(schedule is null || zone!=schedule.ZoneId ||
                   string.IsNullOrWhiteSpace(schedule.Source) ||
                   !(schedule.Source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
                     schedule.Source.StartsWith("MEASURED:",StringComparison.Ordinal)||
                     schedule.Source.StartsWith("MODEL:",StringComparison.Ordinal)) ||
                   schedule.AvailableHeatingWatts is null || schedule.AvailableCoolingWatts is null ||
                   schedule.AvailableHeatingWatts.Count!=n || schedule.AvailableCoolingWatts.Count!=n ||
                   schedule.AvailableHeatingWatts.Any(x=>!double.IsFinite(x)||x<0) ||
                   schedule.AvailableCoolingWatts.Any(x=>!double.IsFinite(x)||x<0))
                    throw new InvalidOperationException("EN2-4C1-EXEC-002: complete source-backed, finite terminal capacities required: "+zone);
            }
        }
        using var executorProfile=EpbExecutionProfiler.Measure("Executor.ZoneHourLoop");
        EpbExecutionProfiler.Gauge("solver.zone_count",inputs.Count);
        EpbExecutionProfiler.Gauge("solver.total_hours",n);
        EpbExecutionProfiler.Count("solver.zone_hours_expected",(long)inputs.Count*n);
        using var trace=EawHourlyTraceSession.Start(traceSettings,n);
        // P4: the executor calls the ISO solver for one zone-hour at a time.
        // Keep LU workspaces for the duration of THIS physical calculation only,
        // with one independent workspace per ZoneId (never process-global).
        var matrixWorkspaces=inputs.Keys.ToDictionary(x=>x,_=>new Iso52016HourlySolver.MatrixWorkspace(),StringComparer.Ordinal);
        var states=inputs.ToDictionary(x=>x.Key,x=>(IReadOnlyList<double>?)null,StringComparer.Ordinal);
        var previousSurface=new Dictionary<(string Zone,string Element),double>();
        foreach(var (z,input) in inputs)foreach(var e in input.Elements.Where(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone))previousSurface[(z,e.ElementId)]=input.InitialStateTemperatureCelsius;
        var previousReturnAir=inputs.ToDictionary(x=>x.Key,x=>x.Value.InitialStateTemperatureCelsius,StringComparer.Ordinal);
        var heatRecoveryActiveHours=inputs.Keys.ToDictionary(x=>x,_=>0,StringComparer.Ordinal);
        var heatRecoveryBypassHours=inputs.Keys.ToDictionary(x=>x,_=>0,StringComparer.Ordinal);
        var ventilationActiveHours=inputs.Keys.ToDictionary(x=>x,_=>0,StringComparer.Ordinal);
        var nightVentilationActiveHours=inputs.Keys.ToDictionary(x=>x,_=>0,StringComparer.Ordinal);
        var ventilationFlowSum=inputs.Keys.ToDictionary(x=>x,_=>0d,StringComparer.Ordinal);
        var ventilationFlowMax=inputs.Keys.ToDictionary(x=>x,_=>0d,StringComparer.Ordinal);
        var lightingControlledHours=inputs.Keys.ToDictionary(x=>x,_=>0,StringComparer.Ordinal);
        var previousLightingOn=inputs.Keys.ToDictionary(x=>x,_=>false,StringComparer.Ordinal);
        var lightingAdjustedHours=inputs.Keys.ToDictionary(x=>x,_=>0,StringComparer.Ordinal);
        var lightingFactorSum=inputs.Keys.ToDictionary(x=>x,_=>0d,StringComparer.Ordinal);
        var lightingFactorMax=inputs.Keys.ToDictionary(x=>x,_=>0d,StringComparer.Ordinal);
        var lightingTvSum=inputs.Keys.ToDictionary(x=>x,_=>0d,StringComparer.Ordinal);
        var lightingTvCount=inputs.Keys.ToDictionary(x=>x,_=>0,StringComparer.Ordinal);
        var daylightDeskHours=model.SystemOwnership.ByZoneId.Values.Any(x=>x.LightingDaylightDeskModel is not null)
            ?inputs.Keys.ToDictionary(z=>z,z=>new EawLightingDeskHourResult?[n],StringComparer.Ordinal)
            :null;
        var en15193Receipts=nativeEn15193Lighting is null?null:
            nativeEn15193Lighting.CircuitHoursByZoneId.Keys.ToDictionary(z=>z,z=>new LightingHourResult[n],StringComparer.Ordinal);
        var zoneGeometry=model.BuildingModel.Zones.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);
        var executionDiagnostics=new List<string>();
        var adaptiveByZone=PrepareAdaptiveControls(materialization,adaptiveControls,executionDiagnostics);
        var avfByZone=PrepareAvfControls(materialization,avfControls,executionDiagnostics);
        var adaptiveElements=adaptiveByZone.Values.SelectMany(x=>x).Select(x=>x.Definition.ElementId).ToHashSet(StringComparer.Ordinal);
        var avfElements=avfByZone.Values.SelectMany(x=>x).Select(x=>x.Definition.ElementId).ToHashSet(StringComparer.Ordinal);
        var sharedElements=adaptiveElements.Intersect(avfElements,StringComparer.Ordinal).ToArray();
        if(sharedElements.Length>0)throw new InvalidOperationException("Stage-E regular adaptive and automatic AVF controls cannot own the same transparent element: "+string.Join(", ",sharedElements));
        var conflictingZones=adaptiveByZone.Keys.Intersect(avfByZone.Keys,StringComparer.Ordinal).ToArray();
        if(conflictingZones.Length>0)throw new NotSupportedException("Stage-E regular adaptive and automatic AVF controls currently cannot coexist in the same ISO 52016-1 zone solve because both require the interactive transparent-state ownership seam. Split the controls by zone or use the Advanced validation route: "+string.Join(", ",conflictingZones));
        var simpleSolarByZone=PrepareSimpleSolarProtectionControls(materialization,adaptiveByZone,avfByZone,executionDiagnostics);
        // WP013-R4: simple solar and daylight lighting have transaction-safe
        // one-hour preview. Advanced Stage-E adaptive and AVF controllers retain
        // their own rolling hysteresis histories, which are NOT yet replay-safe.
        if(coupledHuman is not null && (adaptiveByZone.Count>0 || avfByZone.Count>0))
            throw new InvalidOperationException("WP013-R4-HOLD: advanced Stage E/AVF requires a separately qualified snapshot/rollback controller protocol");
        if((adaptiveByZone.Count>0||avfByZone.Count>0) && first.InitializationHours<24)
            throw new InvalidOperationException($"Stage-E automatic runtime control requires at least 24 initialization hours to obtain completed ISO 52016-1 rolling history; input has {first.InitializationHours}. Raw/explicit signal control remains available in Advanced for validation fixtures.");
        var required=terminalCapacities is null?null:NewSeries(inputs,n);var load=NewSeries(inputs,n);var op=NewSeries(inputs,n);var air=NewSeries(inputs,n);var rad=NewSeries(inputs,n);var solar=NewSeries(inputs,n);var free=NewSeries(inputs,n);
        var surface=inputs.ToDictionary(x=>x.Key,x=>x.Value.Elements.ToDictionary(e=>e.ElementId,_=>new double[n],StringComparer.Ordinal),StringComparer.Ordinal);
        var humanReceipts=coupledHuman is null?null:inputs.Keys.ToDictionary(z=>z,
            z=>new EawCoupledHumanHourReceipt[n],StringComparer.Ordinal);
        var dynamicRh=coupledHuman is null?null:inputs.Keys.ToDictionary(z=>z,z=>new double[n],StringComparer.Ordinal);
        for(var step=0;step<n;step++)
        {
            if(step==first.InitializationHours && adaptiveByZone.Values.SelectMany(x=>x).Any(x=>x.ControlledHours==0))
                throw new InvalidOperationException("Stage-E adaptive control did not establish a source-backed executable state during initialization. Annual output cannot begin with an invented or unresolved prior adaptive state.");
            if(step==first.InitializationHours && avfByZone.Values.SelectMany(x=>x).Any(x=>x.ControlledHours==0))
                throw new InvalidOperationException("Stage-E automatic AVF Table-34 control did not establish a source-backed executable state during initialization. Annual output cannot begin with an invented RAD mode, neutral mode or AVF state.");
            var stageJPhysical=nativeAirNetwork?.ResolveHour(step,previousReturnAir,first.Boundary.DurationSeconds[step]/3600d);
            var currentAir=new Dictionary<string,double>(StringComparer.Ordinal);var currentSurface=new Dictionary<(string Zone,string Element),double>();
            var dynamicMoistureByZone=coupledHuman is null?null:new Dictionary<string,double>(StringComparer.Ordinal);
            // These controllers hold proposed states only. Commit follows the
            // one physical Stage J2 humidity confirmation for all zones.
            var pendingSimpleSolarTransactions=new List<EawSimpleSolarProtectionHourController>();
            foreach(var zoneId in model.AnnexDHourlyExecutionOrder)
            {
                using var zoneStepScope=EpbExecutionProfiler.Measure("Executor.ZoneHour."+zoneId,true);
                EpbExecutionProfiler.Count("solver.zone_hours_executed",1);
                var baseInput=inputs[zoneId];var b=baseInput.Boundary;
                var system=model.SystemOwnership.ByZoneId[zoneId];
                var ventilationState=materialization.VentilationOperatingStatesByZoneId.TryGetValue(zoneId,out var ownedVentilationStates)
                    ? ownedVentilationStates[step]
                    : materialization.OperatingStatesByZoneId[zoneId][step];
                var zoneRecord=zoneGeometry[zoneId];
                var physicalSource=stageJPhysical is not null?stageJPhysical[zoneId]:
                    physicalAirflowByZoneId is null?null:physicalAirflowByZoneId[zoneId][step];
                // Source-confirmed EN 16798-7 ACTUAL airflow always owns the airflow boundary.
                // Existing use-profile requirements/controller must not create a second source.
                EawHourlyVentilationControlResult airflow;
                EawHourlyVentilationSupplyControlResult supplyControl;
                En16798Part7Iso52016Coupling.HourBoundary? physicalBoundary=null;
                double actualQv, baseH, baseMechanicalSupply;
                if(physicalSource is not null)
                {
                    var prescribedMechanicalMass=physicalSource.PrescribedPaths
                        .Where(x=>x.Category==En16798Part7Method1Expanded.PathCategory.MechanicalSupply)
                        .Sum(x=>x.SignedMassKgH);
                    if(prescribedMechanicalMass>1e-9 && !system.MechanicalVentilationInstalled)
                        throw new InvalidOperationException("HOLD: EN16798-7 mechanical supply has no Zone Manager mechanical equipment owner: "+zoneId);
                    var rhoOutdoor=En16798Part7Method1Expanded.AirDensity(
                        b.OutdoorAirTemperatureCelsius[step]+273.15d,
                        physicalSource.ReferenceOutdoorTemperatureK,physicalSource.ReferenceDensityKgM3);
                    var mechanicalQv=prescribedMechanicalMass/rhoOutdoor/3600d;
                    // One physical supply owner. Do not even evaluate the legacy
                    // zoning supply controller when the shared AHU supplies this hour.
                    if(nativeAirNetwork?.PhysicalSupplyTemperatureC(step,zoneId) is { } plantSupplyC)
                        supplyControl=new EawHourlyVentilationSupplyControlResult(
                            plantSupplyC,false,false,"EN16798_STAGE_J2_SHARED_AHU_PHYSICAL_SUPPLY");
                    else
                        supplyControl=EawHourlyVentilationRuntimeController.ResolveSupplyTemperature(
                            system,b.OutdoorAirTemperatureCelsius[step],previousReturnAir[zoneId],
                            b.HeatingSetpointCelsius[step],b.CoolingSetpointCelsius[step],mechanicalQv);
                    // EN 16798-7 operator indexes one 8760/8784-hour year; the ISO
                    // initialisation prefix is the end of the preceding climate year.
                    var physicalYearHour=(step-first.InitializationHours+first.AnnualHours)%first.AnnualHours;
                    physicalBoundary=En16798Part7Iso52016Coupling.SolveHour(
                        physicalSource with { Hour=physicalYearHour },
                        previousReturnAir[zoneId],b.OutdoorAirTemperatureCelsius[step],
                        supplyControl.SupplyAirTemperatureCelsius);
                    physicalReceipts![zoneId][step]=physicalBoundary;
                    var massIn=physicalBoundary.Airflow.TotalIncomingMassKgH;
                    actualQv=massIn/rhoOutdoor/3600d;
                    baseH=physicalBoundary.EquivalentHWattsPerKelvin;
                    baseMechanicalSupply=physicalBoundary.EquivalentSupplyTemperatureC;
                    airflow=new EawHourlyVentilationControlResult(actualQv,1d,mechanicalQv>1e-12,false,
                        "EN16798_7_METHOD1_ACTUAL_SOURCE_PHYSICAL_MASS_BALANCE");
                }
                else
                {
                    airflow=EawHourlyVentilationRuntimeController.ResolveDynamic(
                        system,ventilationState,zoneRecord.FloorAreaM2,
                        b.OutdoorAirTemperatureCelsius[step],previousReturnAir[zoneId],
                        b.HeatingSetpointCelsius[step],b.CoolingSetpointCelsius[step]);
                    actualQv=airflow.OutdoorAirflowCubicMetresPerSecond;
                    supplyControl=EawHourlyVentilationRuntimeController.ResolveSupplyTemperature(
                        system,b.OutdoorAirTemperatureCelsius[step],previousReturnAir[zoneId],
                        b.HeatingSetpointCelsius[step],b.CoolingSetpointCelsius[step],actualQv);
                    baseMechanicalSupply=supplyControl.SupplyAirTemperatureCelsius;
                    baseH=Iso52016AnnexD.VentilationHeatTransferCoefficientWattsPerKelvin(actualQv,model.Climate.ElevationM);
                }
                if(actualQv>1e-12) ventilationActiveHours[zoneId]++;
                if(airflow.NightVentilationActive) nightVentilationActiveHours[zoneId]++;
                ventilationFlowSum[zoneId]+=actualQv;
                ventilationFlowMax[zoneId]=Math.Max(ventilationFlowMax[zoneId],actualQv);
                if(supplyControl.HeatRecoveryActive) heatRecoveryActiveHours[zoneId]++;
                if(supplyControl.HeatRecoveryBypassed) heatRecoveryBypassHours[zoneId]++;
                var incoming=model.AnnexDInterfaces.SelectMany(i=>Incoming(i,zoneId,currentAir)).ToArray();
                var interH=incoming.Sum(x=>x.H);
                var supply=baseH+interH>0?(baseH*baseMechanicalSupply+incoming.Sum(x=>x.H*x.T))/(baseH+interH):baseMechanicalSupply;
                var adjacent=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
                foreach(var e in baseInput.Elements.Where(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone))
                {
                    var boundaryId=e.ElementId[3..];var i=model.AnnexDInterfaces.FirstOrDefault(x=>x.BoundaryIdsA.Contains(boundaryId,StringComparer.Ordinal)||x.BoundaryIdsB.Contains(boundaryId,StringComparer.Ordinal))
                        ??throw new InvalidOperationException($"No Annex-D interface owns interzone element {e.ElementId}.");
                    var other=zoneId==i.ZoneA?i.ZoneB:i.ZoneA;var otherBoundaries=zoneId==i.ZoneA?i.BoundaryIdsB:i.BoundaryIdsA;
                    var vals=otherBoundaries.Select(ob=>previousSurface.TryGetValue((other,$"IZ:{ob}"),out var t)?t:inputs[other].InitialStateTemperatureCelsius).ToArray();
                    adjacent[e.ElementId]=new[]{vals.Average()};
                }
                var oneBoundary=new Iso52016HourlyBoundaryInput(new[]{b.DurationSeconds[step]},new[]{b.OutdoorAirTemperatureCelsius[step]},new[]{supply},new[]{baseH+interH},new[]{b.InternalHeatGainsWatts[step]},new[]{b.HeatingSetpointCelsius[step]},new[]{b.CoolingSetpointCelsius[step]},
                    b.IncidentSolarIrradianceByOrientationWattsPerSquareMetre.ToDictionary(kv=>kv.Key,kv=>(IReadOnlyList<double>)new[]{kv.Value[step]},StringComparer.Ordinal),
                    b.MonthIndexOneBased is null?null:new[]{b.MonthIndexOneBased[step]},adjacent.Count==0?null:adjacent)
                {
                    AdditionalSystemConvectiveHeatWatts=(b.AdditionalSystemConvectiveHeatWatts is not null ||
                        nativeAirNetwork?.HasZoneLatentSurfacePhysics==true)?new[]{(b.AdditionalSystemConvectiveHeatWatts?[step]??0d)+
                        (nativeAirNetwork?.PhysicalLatentConvectiveWatts(step,zoneId)??0d)}:null,
                    AdditionalSystemRadiantHeatWatts=(b.AdditionalSystemRadiantHeatWatts is not null ||
                        nativeAirNetwork?.HasZoneLatentSurfacePhysics==true)?new[]{(b.AdditionalSystemRadiantHeatWatts?[step]??0d)+
                        (nativeAirNetwork?.PhysicalLatentRadiantWatts(step,zoneId)??0d)}:null,
                };
                LightingHourInput? en15193Source=null;
                LightingHourResult? en15193Preliminary=null;
                var en15193ExistingLighting=0d;
                if(nativeEn15193Lighting is not null && nativeEn15193Lighting.CircuitHoursByZoneId.TryGetValue(zoneId,out var en15193Hours))
                {
                    en15193Source=en15193Hours[step];
                    en15193Preliminary=EpbLightingBridge.CalculateHours(new[]{en15193Source})[0];
                    en15193ExistingLighting=materialization.BaseLightingHeatGainWattsByZoneId[zoneId][step];
                    if(oneBoundary.InternalHeatGainsWatts[0]+1e-6<en15193ExistingLighting)
                        throw new InvalidOperationException("WP014-HOLD: existing lighting heat exceeds zone gains; no unverified substitution");
                    var nonLighting=Math.Max(0,oneBoundary.InternalHeatGainsWatts[0]-en15193ExistingLighting);
                    var lightingControlIntent=model.OperatingContextByZoneId[zoneId].OperatingProfile.LightingRuntimeControl;
                    var dynamicRequested=lightingControlIntent?.Kind is EpbLightingRuntimeControlKind.DaylightResponsive or EpbLightingRuntimeControlKind.IlluminanceClosedLoop
                        || system.LightingDaylightDeskModel is not null;
                    if(dynamicRequested)
                    {
                        // The existing non-committing R4 controller can only change standard internal
                        // gains with the ISO solver's 40%/60% intrinsic split. Dynamic branch thus
                        // requires an identical heat split; standby stays a static system gain.
                        if(Math.Abs(en15193Source.RadiantHeatFraction-0.60)>1e-12 ||
                            en15193Source.OperationHeatRetainedInZoneFraction<=0 ||
                            en15193Source.InstalledPowerW<=0)
                            throw new InvalidOperationException("WP014-HOLD: dynamic daylight requires 40/60 solver split and positive retained operation power");
                        var operationW=en15193Preliminary.OperationElectricalEnergyKwh*1000/en15193Source.TimeStepHours*
                            en15193Source.OperationHeatRetainedInZoneFraction;
                        oneBoundary=oneBoundary with { InternalHeatGainsWatts=new[]{nonLighting+operationW} };
                    }
                    else
                        oneBoundary=oneBoundary with { InternalHeatGainsWatts=new[]{nonLighting} };
                    // Standby (and static branch operation) is a separate source-owned zone heat
                    // transfer with explicit convective/radiant fractions, not extra electricity.
                    var extraConv=dynamicRequested
                        ? en15193Preliminary.StandbyElectricalEnergyKwh*1000/en15193Source.TimeStepHours*
                          en15193Source.StandbyHeatRetainedInZoneFraction*(1-en15193Source.RadiantHeatFraction)
                        : en15193Preliminary.ConvectiveHeatGainW;
                    var extraRad=dynamicRequested
                        ? en15193Preliminary.StandbyElectricalEnergyKwh*1000/en15193Source.TimeStepHours*
                          en15193Source.StandbyHeatRetainedInZoneFraction*en15193Source.RadiantHeatFraction
                        : en15193Preliminary.RadiantHeatGainW;
                    oneBoundary=oneBoundary with
                    {
                        AdditionalSystemConvectiveHeatWatts=new[]{(oneBoundary.AdditionalSystemConvectiveHeatWatts?[0]??0)+extraConv},
                        AdditionalSystemRadiantHeatWatts=new[]{(oneBoundary.AdditionalSystemRadiantHeatWatts?[0]??0)+extraRad}
                    };
                }
                IEawHourlyLightingController? lightingController=null;
                var operatingContext=model.OperatingContextByZoneId[zoneId];
                var lightingControl=operatingContext.OperatingProfile.LightingRuntimeControl;
                // Once a user explicitly authorizes an on/off or dimming capability in a new
                // Zone Manager system, no old continuously fractional SIA tau-v shortcut may
                // masquerade as a physical 0/100 switch. Require sourced lux coefficients.
                if(system.LightingDimmingAvailable is not null && system.LightingDaylightDeskModel is null &&
                   lightingControl?.Kind==EpbLightingRuntimeControlKind.DaylightResponsive)
                    throw new InvalidOperationException("WP014-R1-HOLD: new authored ON/OFF or DIMMING lighting requires sourced desk lux model; old relative tau-v is research-only.");
                if((lightingControl?.Kind is EpbLightingRuntimeControlKind.DaylightResponsive or EpbLightingRuntimeControlKind.IlluminanceClosedLoop ||
                    system.LightingDaylightDeskModel is not null) && system.LightingSystemAssigned)
                {
                    var baseLighting=en15193Source is not null
                        ? en15193Preliminary!.OperationElectricalEnergyKwh*1000/en15193Source.TimeStepHours*
                          en15193Source.OperationHeatRetainedInZoneFraction
                        : materialization.BaseLightingHeatGainWattsByZoneId.TryGetValue(zoneId,out var baseLightingSeries)?baseLightingSeries[step]:0d;
                    var connectedWm2=en15193Source is not null
                        ? en15193Source.InstalledPowerW*en15193Source.OperationHeatRetainedInZoneFraction/zoneRecord.FloorAreaM2
                        : system.LightingSpecificConnectedPowerWattsPerSquareMetre??operatingContext.OperatingProfile.LightingGainWm2;
                    if(connectedWm2 is >0d)
                    {
                        var maximumLighting=Math.Max(baseLighting,connectedWm2.Value*zoneRecord.FloorAreaM2);
                        var availability=lightingControl?.SourceAvailability24 is { Count:24 } a
                            ? a[materialization.OperatingStatesByZoneId[zoneId][step].SourceHour1To24-1]
                            : Math.Clamp(materialization.OperatingStatesByZoneId[zoneId][step].OccupancyFactor,0d,1d);
                        if(system.LightingDaylightDeskModel is not null || lightingControl?.Kind==EpbLightingRuntimeControlKind.IlluminanceClosedLoop)
                        {
                            var fullControl=(lightingControl??throw new InvalidOperationException("WP014-R1-HOLD: zone use lux target is missing")) with
                            {
                                Kind=EpbLightingRuntimeControlKind.IlluminanceClosedLoop,
                                DeskIlluminanceModel=system.LightingDaylightDeskModel??lightingControl.DeskIlluminanceModel,
                                RatedArtificialIlluminanceLux=system.LightingRatedArtificialIlluminanceLux??lightingControl.RatedArtificialIlluminanceLux,
                                DimmingCurve=system.LightingDimmingCurve??lightingControl.DimmingCurve,
                                SwitchingGroups=system.LightingSwitchingGroups??lightingControl.SwitchingGroups
                            };
                            fullControl.Validate();
                            lightingController=new EawLuxClosedLoopLightingController(fullControl,
                                system.LightingDimmingAvailable??false,baseLighting,maximumLighting,
                                availability>1e-12,previousLightingOn[zoneId]);
                        }
                        else
                            lightingController=new EawSiaDaylightResponsiveLightingController(baseLighting,maximumLighting,lightingControl!,availability);
                    }
                }
                var one=baseInput with{Boundary=oneBoundary,InitializationHours=0,AnnualHours=1,InitialStateSnapshot=states[zoneId],DynamicTransparentStatesByElementId=null,InteractiveTransparentStateController=null,DynamicDetailedTransparentStatesByElementId=null,InteractiveDetailedTransparentStateController=null,InteractiveInternalGainsController=lightingController,MatrixWorkspace=matrixWorkspaces[zoneId],CaptureValidationTrace=trace?.NeedsSolverValidation(zoneId,step)==true};
                if(terminalCapacities is not null)
                {
                    var available=terminalCapacities[zoneId];
                    one=one with { Zone=one.Zone with {
                        MaximumHeatingPowerWatts=Math.Min(one.Zone.MaximumHeatingPowerWatts,available.AvailableHeatingWatts[step]),
                        MaximumCoolingPowerWatts=Math.Min(one.Zone.MaximumCoolingPowerWatts,available.AvailableCoolingWatts[step]) }};
                }
                var solverStart=EpbExecutionProfiler.Current?.Mode==EpbProfileMode.Deep ? Stopwatch.GetTimestamp() : 0L;
                Iso52016HourlySolverResult r;
                var zoneControls=adaptiveByZone.TryGetValue(zoneId,out var ownedControls)?ownedControls:Array.Empty<EawAdaptiveRuntimeState>();
                var zoneAvfControls=avfByZone.TryGetValue(zoneId,out var ownedAvfControls)?ownedAvfControls:Array.Empty<EawAvfRuntimeState>();
                var zoneSimpleSolar=simpleSolarByZone.TryGetValue(zoneId,out var ownedSimpleSolar)?ownedSimpleSolar:Array.Empty<EawSimpleSolarProtectionRuntimeState>();
                var needsBootstrap=zoneControls.Any(x=>!x.HasCompleted24Hours)||zoneAvfControls.Any(x=>!x.HasCompleted24Hours);
                var stageEControlExecuted=false;
                if(coupledHuman is not null)
                {
                    // Preview is non-committing. Every Picard iteration calls the
                    // ORIGINAL ISO 52016 matrix with exactly the same starting
                    // node vector and the same prepared Stage J2 physical network.
                    // Substitution removes the legacy people term from base gains;
                    // human convective/radiant gains are inserted once as separate
                    // thermal terms. Moisture is replaced once in Stage J2 commit.
                    if(zoneControls.Count>0||zoneAvfControls.Count>0)
                        throw new InvalidOperationException("WP013-R4-HOLD: advanced Stage-E control is not transaction safe");
                    // The trial controller NEVER commits while the nonlinear
                    // person/thermal/humidity Picard loop repeats this one hour.
                    EawSimpleSolarProtectionHourController? simplePreview=null;
                    if(zoneSimpleSolar.Count>0)
                    {
                        if(lightingController is not null && zoneSimpleSolar.Any(x=>x.ActiveDaylightTransmittance is null))
                            throw new InvalidOperationException("WP013-R4-HOLD: daylight-responsive lighting + dynamic solar protection requires an independently sourced activated tau-v for each opening; gTot is not tau-v");
                        simplePreview=BuildSimpleSolarProtectionHourController(one,zoneSimpleSolar,true);
                        one=one with { InteractiveTransparentStateController=simplePreview };
                    }
                    if(physicalBoundary is null)
                        throw new InvalidOperationException("WP013-R2-HOLD: Stage J2 physical receipt missing");
                    var operatingState=materialization.OperatingStatesByZoneId[zoneId][step];
                    var personProfile=operatingContext.OperatingProfile;
                    var persons=zoneRecord.FloorAreaM2/personProfile.OccupancyAreaM2PerPerson!.Value*
                        operatingState.OccupancyFactor;
                    var oldPeople=zoneRecord.FloorAreaM2*(operatingState.OccupantsDryGainWm2??0d);
                    var nonHuman=coupledHuman.NonHumanMoistureKgHByZone[zoneId][step];
                    var duration=oneBoundary.DurationSeconds[0]/3600d;
                    var pressure=nativeAirNetwork!.AtmosphericPressurePa(step,zoneId);
                    var previousRatio=nativeAirNetwork.ClosedLoop!.PreviousHumidityRatio[zoneId];
                    var (solvedHuman,personReceipt,executedOne)=EawIso7730CoupledHour.Solve(
                        step,zoneId,one,oldPeople,persons,personProfile.HumanPhysiology!,nonHuman,
                        previousRatio,pressure,
                        generation=>nativeAirNetwork.PreviewZoneHumidityRatio(step,zoneId,
                            physicalBoundary,generation,duration),coupledHuman);
                    r=solvedHuman;
                    one=executedOne;
                    if(simplePreview is not null) pendingSimpleSolarTransactions.Add(simplePreview);
                    humanReceipts![zoneId][step]=personReceipt;
                    dynamicRh![zoneId][step]=personReceipt.RelativeHumidityPercent;
                    dynamicMoistureByZone![zoneId]=nonHuman+personReceipt.Human.WaterVaporKgH;
                    if(personReceipt.Human.BodyStorageResidualW is { } storage &&
                       Math.Abs(storage)>0.01)
                        EpbExecutionProfiler.Count("wp013.dynamic_human_nonzero_storage_residual",1);
                    EpbExecutionProfiler.Count("wp013.dynamic_human_iteration_count",personReceipt.Iterations);
                }
                else if((zoneControls.Count==0&&zoneAvfControls.Count==0) || needsBootstrap)
                {
                    r=zoneSimpleSolar.Count>0?ExecuteSimpleSolarProtectionHour(one,zoneSimpleSolar):Iso52016HourlySolver.Calculate(one);
                    foreach(var c in zoneControls)c.BootstrapHours++;
                    foreach(var c in zoneAvfControls)c.BootstrapHours++;
                }
                else
                {
                    try{r=zoneAvfControls.Count>0?ExecuteActivelyVentilatedFacadeHour(materialization,zoneId,step,one,zoneAvfControls):ExecuteAdaptiveEnvelopeHour(materialization,zoneId,step,one,zoneControls,zoneSimpleSolar);stageEControlExecuted=true;}
                    catch(InvalidOperationException ex) when(step<baseInput.InitializationHours &&
                        (ex.Message.Contains("RAD threshold deadband",StringComparison.Ordinal) ||
                         ex.Message.Contains("requires a previous occupied state",StringComparison.OrdinalIgnoreCase)))
                    {
                        // EAW initialization policy (not an ISO default): when the first executable control decision
                        // requires unknown persistence history, keep the base ISO 52016-1 state for this warm-up hour.
                        // No prior RAD mode or last-occupied manual state is invented; annual output starts only after
                        // a source-backed executable state has actually been established during initialization.
                        r=Iso52016HourlySolver.Calculate(one);
                        foreach(var c in zoneControls)c.BootstrapHours++;
                        foreach(var c in zoneAvfControls)c.BootstrapHours++;
                    }
                }
                if(solverStart!=0)
                {
                    EpbExecutionProfiler.ObserveZoneHour(zoneId,step,Stopwatch.GetElapsedTime(solverStart).TotalMilliseconds,baseInput.Elements.Count);
                    EpbExecutionProfiler.Count("solver.hour_of_day."+(step%24),1,true);
                    if(baseInput.Boundary.MonthIndexOneBased is { } months)EpbExecutionProfiler.Count("solver.month."+months[step],1,true);
                }
                if(lightingController is EawLuxClosedLoopLightingController lux && daylightDeskHours is not null)
                {
                    daylightDeskHours[zoneId][step]=new EawLightingDeskHourResult(step,
                        lux.LastDeskIlluminanceLux!.Value,lux.LastArtificialIlluminanceLux!.Value,
                        model.OperatingContextByZoneId[zoneId].OperatingProfile.LightingRuntimeControl?.TargetIlluminanceLux ?? 0d,
                        lux.LastCurrentVisibleTransmittance!.Value,lux.LastResolvedFactor,lux.LastLightOn,
                        EawEn15193HourlyFlux.LuxQualification);
                }
                if(lightingController is not null)
                {
                    lightingController.CommitAcceptedHour();
                    previousLightingOn[zoneId]=lightingController.LastLightOn;
                }
                if(en15193Preliminary is not null)
                {
                    var accepted=en15193Source is not null && lightingController is not null
                        ? EawEn15193HourlyFlux.AcceptedWithDaylightControl(
                            en15193Source,en15193Preliminary,en15193Source.InstalledPowerW,lightingController.LastResolvedFactor,
                            lightingController is EawLuxClosedLoopLightingController
                                ? EawEn15193HourlyFlux.LuxQualification
                                : EawEn15193HourlyFlux.DynamicQualification)
                        : en15193Preliminary;
                    en15193Receipts![zoneId][step]=accepted;
                }
                RecordTraceHour(trace,materialization,zoneId,step,one,r,airflow,supplyControl,actualQv,baseH+interH,supply,previousReturnAir[zoneId],lightingController,zoneControls,zoneAvfControls,stageEControlExecuted,
                    humanReceipts is null?null:humanReceipts[zoneId][step]);
                states[zoneId]=r.FinalStateSnapshot;load[zoneId][step]=r.SignedLoadWatts[0];
                if(required is not null) required[zoneId][step]=r.UnconstrainedRequiredLoadWatts?[0]
                    ?? throw new InvalidOperationException("EN2-4C1-EXEC-003: ISO solver did not expose the same-state required load.");op[zoneId][step]=r.OperativeTemperatureCelsius[0];air[zoneId][step]=r.AirTemperatureCelsius[0];rad[zoneId][step]=r.MeanRadiantTemperatureCelsius[0];solar[zoneId][step]=r.SolarGainWatts[0];free[zoneId][step]=r.FreeFloatingOperativeTemperatureCelsius![0];currentAir[zoneId]=r.AirTemperatureCelsius[0];
                if(lightingController is not null)
                {
                    lightingControlledHours[zoneId]++;
                    if(lightingController.LastAdjusted) lightingAdjustedHours[zoneId]++;
                    lightingFactorSum[zoneId]+=lightingController.LastResolvedFactor;
                    lightingFactorMax[zoneId]=Math.Max(lightingFactorMax[zoneId],lightingController.LastResolvedFactor);
                    if(lightingController.LastCurrentVisibleTransmittance is { } currentTv) { lightingTvSum[zoneId]+=currentTv; lightingTvCount[zoneId]++; }
                }
                foreach(var c in zoneControls)c.Commit(oneBoundary.DurationSeconds[0],r.SignedLoadWatts[0],r.OperativeTemperatureCelsius[0],oneBoundary.OutdoorAirTemperatureCelsius[0]);
                foreach(var c in zoneAvfControls)c.Commit(oneBoundary.DurationSeconds[0],r.SignedLoadWatts[0],r.OperativeTemperatureCelsius[0],oneBoundary.OutdoorAirTemperatureCelsius[0]);
                foreach(var (element,series) in r.InsideSurfaceTemperatureCelsiusByElementId!){surface[zoneId][element][step]=series[0];currentSurface[(zoneId,element)]=series[0];}
            }
            foreach(var kv in currentSurface) previousSurface[kv.Key]=kv.Value;
            if(nativeAirNetwork is not null)
                nativeAirNetwork.ConfirmHour(step,inputs.Keys.ToDictionary(z=>z,z=>physicalReceipts![z][step],StringComparer.Ordinal),
                    previousReturnAir,first.Boundary.DurationSeconds[step]/3600d,currentAir,dynamicMoistureByZone);
            if(coupledHuman is not null)
            {
                foreach(var zoneId in inputs.Keys)
                    if(Math.Abs(nativeAirNetwork!.ClosedLoop!.PreviousHumidityRatio[zoneId]-humanReceipts![zoneId][step].EndHumidityRatio)>1e-10)
                        throw new InvalidOperationException("WP013-R4-HOLD: preview differs from the one physical Stage J2 humidity commit for "+zoneId);
                // Only the accepted solution may advance solar hysteresis.
                // Each simple solar runtime state is owned by exactly one zone.
                foreach(var tx in pendingSimpleSolarTransactions)tx.CommitAcceptedHour();
            }
            foreach(var kv in currentAir) previousReturnAir[kv.Key]=kv.Value;
        }
        if(en15193Receipts is not null)
        {
            foreach(var (z,rows) in en15193Receipts.OrderBy(x=>x.Key,StringComparer.Ordinal))
            {
                var yearKwh=rows.Skip(first.InitializationHours).Take(first.AnnualHours)
                    .Sum(x=>x.TotalElectricalEnergyKwh);
                var thermalWh=rows.Skip(first.InitializationHours).Take(first.AnnualHours)
                    .Sum(x=>x.RetainedThermalEnergyWh);
                executionDiagnostics.Add($"WP014_EN15193_PHYSICAL_LIGHTING:{z}:reporting-electric={yearKwh.ToString("0.######",CultureInfo.InvariantCulture)} kWh;"+
                    $"retained-zone-heat={thermalWh.ToString("0.######",CultureInfo.InvariantCulture)} Wh;"+
                    " final-carrier-owner=AT_H5059_EXISTING_LEDGER;read-only-not-extra-posting;"+
                    "source-factors-explicit;annual-calendar=EXECUTED_HOURS_NOT_EQ12_ANNUALIZATION;method=EN15193-METHOD1");
            }
        }
        foreach(var zoneId in inputs.Keys.OrderBy(x=>x,StringComparer.Ordinal))
        {
            var system=model.SystemOwnership.ByZoneId[zoneId];
            if(physicalAirflowByZoneId is not null)
                executionDiagnostics.Add($"EN16798_7_ACTUAL_AIRFLOW_COUPLING:{zoneId}:method=1;physical-paths=SOURCE_CONFIRMED;mechanical-and-uncontrolled-mass-inflows=SEPARATE;ISO-52016=EQUIVALENT_SENSIBLE_BOUNDARY;zone-temperature=PREVIOUS_HOUR;fan-electricity=NOT_POSTED;H5057=NOT_POSTED;moisture=NOT_COUPLED");
            executionDiagnostics.Add($"HOURLY_VENTILATION_RUNTIME_EXECUTED:{zoneId}:active-hours={ventilationActiveHours[zoneId]};night-hours={nightVentilationActiveHours[zoneId]};mean-qv={(ventilationFlowSum[zoneId]/n).ToString("0.#####",CultureInfo.InvariantCulture)} m3/s;max-qv={ventilationFlowMax[zoneId].ToString("0.#####",CultureInfo.InvariantCulture)} m3/s;mode={system.VentilationRuntimeControl};schedule={system.VentilationOperatingProfileId??"ZONE_OPERATING_PROFILE"}.");
            if(system.VentilationSupplyControl==EawVentilationSupplyControlMode.HeatRecovery)
                executionDiagnostics.Add($"HOURLY_HEAT_RECOVERY_EXECUTED:{zoneId}:active-hours={heatRecoveryActiveHours[zoneId]};bypass-hours={heatRecoveryBypassHours[zoneId]};control={system.HeatRecoveryControl};return-air=PREVIOUS_HOUR_ZONE_AIR");
            else if(system.VentilationSupplyControl==EawVentilationSupplyControlMode.FixedSupplyTemperature)
                executionDiagnostics.Add($"HOURLY_FIXED_SUPPLY_EXECUTED:{zoneId}:theta-supply={system.FixedSupplyAirTemperatureCelsius!.Value:0.###} C");
            if(materialization.ProcessElectricalPowerWattsByZoneId.TryGetValue(zoneId,out var processSeries) && processSeries.Any(x=>x>1e-12))
            {
                var inp=inputs[zoneId];
                var start=inp.InitializationHours;var end=start+inp.AnnualHours;
                double annualKwh=0d;
                for(var i=start;i<end;i++) annualKwh+=processSeries[i]*(inp.Boundary.DurationSeconds[i]/3600d)/1000d;
                var processRef=model.OperatingContextByZoneId[zoneId].OperatingProfile.ProcessLoadReference;
                executionDiagnostics.Add($"HOURLY_PROCESS_ELECTRICITY_EXECUTED:{zoneId}:annual={annualKwh.ToString("0.###",CultureInfo.InvariantCulture)} kWh;heat-fraction={(processRef?.ZoneSensibleHeatGainFraction?.ToString("0.###",CultureInfo.InvariantCulture)??"UNRESOLVED")}; excluded from thermal gains unless explicitly owned; source={processRef?.Provenance.StandardId??"UNRESOLVED"}.");
            }
            var lightingControl=model.OperatingContextByZoneId[zoneId].OperatingProfile.LightingRuntimeControl;
            if(lightingControl?.Kind is EpbLightingRuntimeControlKind.DaylightResponsive or EpbLightingRuntimeControlKind.IlluminanceClosedLoop
                || system.LightingDaylightDeskModel is not null)
            {
                if(!system.LightingSystemAssigned)
                    executionDiagnostics.Add($"HOURLY_SIA_DAYLIGHT_LIGHTING_NOT_EXECUTED:{zoneId}: use profile requests daylight-responsive lighting but no lighting system is assigned; no artificial-light heat gain is invented.");
                else if(lightingControlledHours[zoneId]>0)
                {
                    var meanFactor=lightingFactorSum[zoneId]/lightingControlledHours[zoneId];
                    var meanTv=lightingTvCount[zoneId]>0?(lightingTvSum[zoneId]/lightingTvCount[zoneId]).ToString("0.###",CultureInfo.InvariantCulture):"n/a";
                    if(system.LightingDaylightDeskModel is not null)
                        executionDiagnostics.Add($"HOURLY_ISO52016PART3_DESK_LUX_LIGHTING:{zoneId}:controlled-hours={lightingControlledHours[zoneId]};dimming={system.LightingDimmingAvailable};method=ISO52016PART3_EQ2_EQ4_SIMPLIFIED; detailed_Rhino_illumination=NOT_QUALIFIED; EN15193_AnnexF9=NOT_QUALIFIED");
                    else
                    executionDiagnostics.Add($"HOURLY_SIA_DAYLIGHT_LIGHTING_EXECUTED:{zoneId}:controlled-hours={lightingControlledHours[zoneId]};adjusted-hours={lightingAdjustedHours[zoneId]};mean-factor={meanFactor.ToString("0.###",CultureInfo.InvariantCulture)};max-factor={lightingFactorMax[zoneId].ToString("0.###",CultureInfo.InvariantCulture)};mean-current-tauv={meanTv};reference-tauv={lightingControl?.ReferenceVisibleTransmittance?.ToString("0.###",CultureInfo.InvariantCulture)??"n/a"};method=EAW_RELATIVE_VISIBLE_TRANSMITTANCE_CORRECTION_FROM_SIA_USER_CODE; solar irradiance is only a daylight-availability gate; no W/m2-to-lux conversion is used; source is ExternalDependency, not verified normative SIA text.");
                }
            }
        }
        foreach(var (zoneId,controls) in simpleSolarByZone.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            foreach(var c in controls.OrderBy(x=>x.OpeningId,StringComparer.Ordinal))
            {
                var radThresholds=c.Mode==EawSimpleSolarProtectionReferenceControl.Irradiance
                    ? $"RL/RH={EawSimpleSolarProtectionReferenceControl.Radiation10KluxWattsPerSquareMetre:0.###}/{EawSimpleSolarProtectionReferenceControl.Radiation15KluxWattsPerSquareMetre:0.###} W/m2"
                    : $"T<22 OPEN; 22<=T<24 RL/RH={EawSimpleSolarProtectionReferenceControl.Radiation15KluxWattsPerSquareMetre:0.###}/{EawSimpleSolarProtectionReferenceControl.Radiation30KluxWattsPerSquareMetre:0.###} W/m2; T>=24 RL/RH={EawSimpleSolarProtectionReferenceControl.Radiation10KluxWattsPerSquareMetre:0.###}/{EawSimpleSolarProtectionReferenceControl.Radiation15KluxWattsPerSquareMetre:0.###} W/m2";
                executionDiagnostics.Add($"HOURLY_SIMPLE_SOLAR_PROTECTION_EXECUTED:{zoneId}:{c.OpeningId}:element={c.ElementId};mode={c.Mode};controlled-hours={c.ControlledHours};active-hours={c.ActiveHours};{radThresholds};irradiance=TOTAL_HEMISPHERICAL_ON_ELEMENT_PLANE;source=ISO52016-3:2023/Amd.1:2025 Annex C Table C.1 reference-derived;Stage-E supersedes direct control.");
            }
        }
        foreach(var (zoneId,controls) in adaptiveByZone.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            if(controls.Any(x=>x.ControlledHours==0))
                throw new InvalidOperationException($"Stage-E adaptive control for zone {zoneId} never obtained an executable Annex-C state during initialization; no initial RAD/state was invented.");
            foreach(var c in controls.OrderBy(x=>x.Definition.ControlId,StringComparer.Ordinal))
                executionDiagnostics.Add($"STAGE_E_E2_AUTOMATIC_SIGNALS:{zoneId}:{c.Definition.ControlId}:element={c.Definition.ElementId};controlled-hours={c.ControlledHours};bootstrap-hours={c.BootstrapHours};HC={c.Definition.HcMethod};last-HC={c.LastHcMode??"n/a"};last-OCC={c.LastOccupancyMode??"n/a"};DAY/RAD/GLARE from ISO52010 incident-plane climate; OCC from resolved Indoor Conditions; DAYL=LX unless a source-backed desk-illuminance model is supplied; TINT/HFLOW same-hour solver-coupled.");
        }
        foreach(var (zoneId,controls) in avfByZone.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            if(controls.Any(x=>x.ControlledHours==0))
                throw new InvalidOperationException($"Stage-E automatic AVF control for zone {zoneId} never obtained an executable Table-34/neutral state during initialization; no initial RAD/AVF mode was invented.");
            foreach(var c in controls.OrderBy(x=>x.Definition.ControlId,StringComparer.Ordinal))
                executionDiagnostics.Add($"STAGE_E_E4_AUTOMATIC_AVF:{zoneId}:{c.Definition.ControlId}:element={c.Definition.ElementId};controlled-hours={c.ControlledHours};bootstrap-hours={c.BootstrapHours};last-HC={c.LastHcMode??"n/a"};last-rule={c.LastTable34RuleId??"n/a"};last-mode={c.LastAvfMode??"n/a"};Part1-cavity-air-path=supply:{c.Definition.SupplyAirViaCavity}/extract:{c.Definition.ExtractAirViaCavity};RAD={c.Definition.RadiationLowThresholdWattsPerSquareMetre:0.###}..{c.Definition.RadiationHighThresholdWattsPerSquareMetre:0.###} W/m2;DAY/HC=RUNTIME_AUTO;RAD=incident-plane+declared-thresholds;HFLOW=same-hour ISO52016-1;Table34=runtime;raw-signal-input=NONE.");
        }
        var zones=new List<EpbThermalBalanceZoneResult>();
        foreach(var zoneId in inputs.Keys.OrderBy(x=>x,StringComparer.Ordinal))
        {
            var inp=inputs[zoneId];var months=inp.Boundary.MonthIndexOneBased??throw new InvalidOperationException("Hourly executor requires MonthIndexOneBased.");var start=inp.InitializationHours;var end=start+inp.AnnualHours;var mh=new double[12];var mc=new double[12];
            for(var i=start;i<end;i++){var h=inp.Boundary.DurationSeconds[i]/3600d;var m=months[i]-1;if(load[zoneId][i]>0)mh[m]+=load[zoneId][i]*h/1000d;else if(load[zoneId][i]<0)mc[m]+=-load[zoneId][i]*h/1000d;}
            var rows=Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,mh[m-1],mc[m-1],null,null,null,null,null,null,null,null,null,null,"ISO52016-hourly-aggregation","ISO52016-hourly-aggregation")).ToArray();
            var hourly=new EpbThermalBalanceHourlyResult(load[zoneId],op[zoneId],air[zoneId],rad[zoneId],solar[zoneId],inp.InitializationHours,inp.AnnualHours){FreeFloatingOperativeTemperatureCelsius=free[zoneId],MonthIndexOneBased=months,
                RelativeHumidityPercent=dynamicRh is null?null:Array.AsReadOnly(dynamicRh[zoneId])};
            zones.Add(new(zoneId,rows,mh.Sum(),mc.Sum(),load[zoneId].Skip(start).Take(inp.AnnualHours).Where(x=>x>0).DefaultIfEmpty(0).Max(),load[zoneId].Skip(start).Take(inp.AnnualHours).Where(x=>x<0).Select(x=>-x).DefaultIfEmpty(0).Max(),hourly));
        }
        var metadata=model.BuildingModel.Zones.OrderBy(z=>z.ZoneId,StringComparer.Ordinal).ToDictionary(
            z=>z.ZoneId,
            z=>new EpbThermalBalanceZoneMetadata(
                z.ZoneId, string.IsNullOrWhiteSpace(z.ExternalKey)?z.ZoneId:z.ExternalKey,
                model.UseByZoneId[z.ZoneId].ProfileId, string.Empty, string.Empty, z.FloorAreaM2),
            StringComparer.Ordinal);
        if(coupledHuman is not null)
            executionDiagnostics.Add("WP013-R4: same-hour ISO52016/person/StageJ2 with transactional simple solar/daylight lighting; SIA clothing interpolation; existing solver MRT; zone-local fixed point; AHU/CO2 controller causal previous-state supply; native Stage J2 moisture replacement, not additive; person moisture GAP-7730-PERSON-MOISTURE-001 open; view-factor MRT not implemented.");
        var result=new EpbThermalBalanceResult(profileId,EpbThermalBalanceMethod.Hourly,"Hourly","EN ISO 52016-1:2017 Clause 6.5 + Annex D",zones,zones.Sum(z=>z.AnnualHeatingNeedKilowattHours),zones.Sum(z=>z.AnnualCoolingNeedKilowattHours),
            materialization.Diagnostics.Concat(model.Diagnostics).Concat(executionDiagnostics).Concat(new[]{"Annex-D coordinator: interzone transmission uses previous-hour adjacent inside-surface state; one-way airflow uses current-hour source-zone air temperature according to the resolved topological order."}).ToArray(),new[]{Iso52016Standard.Source("6.5; Annex D",note:"Phase 7.22 multi-zone hourly coordinator")})
        {
            ZoneMetadataByZoneId=metadata,
        };
        result.Validate();
        var traceHandle=trace?.FinalizeTrace(first.InitializationHours,first.AnnualHours);
        return new EawIso52016HourlyExecutionResult(result,traceHandle)
        {
            RequiredLoadWattsByZoneId=required is null?null:required.ToDictionary(x=>x.Key,x=>(IReadOnlyList<double>)Array.AsReadOnly(x.Value),StringComparer.Ordinal),
            PhysicalAirflowByZoneId=physicalReceipts is null?null:physicalReceipts.ToDictionary(x=>x.Key,x=>(IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>)Array.AsReadOnly(x.Value),StringComparer.Ordinal),
            CoupledHumanByZoneId=humanReceipts is null?null:humanReceipts.ToDictionary(x=>x.Key,x=>(IReadOnlyList<EawCoupledHumanHourReceipt>)Array.AsReadOnly(x.Value),StringComparer.Ordinal),
            LightingDeskHoursByZoneId=daylightDeskHours is null?null:daylightDeskHours.ToDictionary(
                x=>x.Key,x=>(IReadOnlyList<EawLightingDeskHourResult?>)Array.AsReadOnly(x.Value),StringComparer.Ordinal),
            En15193LightingHoursByZoneId=en15193Receipts is null?null:en15193Receipts.ToDictionary(x=>x.Key,x=>(IReadOnlyList<LightingHourResult>)Array.AsReadOnly(x.Value),StringComparer.Ordinal),
            En15193AnnualElectricalKwhByZoneId=en15193Receipts is null?null:en15193Receipts.ToDictionary(x=>x.Key,
                x=>x.Value.Skip(first.InitializationHours).Take(first.AnnualHours).Sum(y=>y.TotalElectricalEnergyKwh),StringComparer.Ordinal)
        };
    }


    private static void RecordTraceHour(
        EawHourlyTraceSession? trace,
        EawIso52016HourlyMaterialization materialization,
        string zoneId,
        int step,
        Iso52016HourlySolverInput one,
        Iso52016HourlySolverResult result,
        EawHourlyVentilationControlResult airflow,
        EawHourlyVentilationSupplyControlResult supplyControl,
        double actualAirflowCubicMetresPerSecond,
        double ventilationHeatTransferCoefficientWattsPerKelvin,
        double supplyAirTemperatureCelsius,
        double previousReturnAirTemperatureCelsius,
        IEawHourlyLightingController? lightingController,
        IReadOnlyList<EawAdaptiveRuntimeState> adaptiveControls,
        IReadOnlyList<EawAvfRuntimeState> avfControls,
        bool controlsExecuted,
        EawCoupledHumanHourReceipt? coupledPerson=null)
    {
        if(trace is null || !trace.ShouldCaptureZone(zoneId,step))return;
        var sample=materialization.PreparedWeatherSamples[step];
        var timestamp=sample.Timestamp;
        var input=materialization.InputsByZoneId[zoneId];
        var initialization=step<input.InitializationHours;
        var operating=materialization.OperatingStatesByZoneId[zoneId][step];
        var ventilationOperating=materialization.VentilationOperatingStatesByZoneId.TryGetValue(zoneId,out var vo)?vo[step]:operating;
        var system=materialization.ResolvedModel.SystemOwnership.ByZoneId[zoneId];
        var zone=materialization.ResolvedModel.BuildingModel.Zones.Single(x=>string.Equals(x.ZoneId,zoneId,StringComparison.Ordinal));
        var floorArea=zone.FloorAreaM2;
        var solverFrame=result.ValidationTrace?.Frames.SingleOrDefault();

        void N(string category,string quantity,EawHourlyTraceScope scope,double value,string unit,string objectId="",int? node=null)
        {
            if(trace.Includes(category,quantity,step,zoneId))
                trace.Record(step,timestamp,category,quantity,scope,zoneId,objectId,value,unit,initialization,node);
        }
        void T(string category,string quantity,EawHourlyTraceScope scope,string? value,string objectId="")
        {
            if(trace.Includes(category,quantity,step,zoneId))
                trace.RecordText(step,timestamp,category,quantity,scope,zoneId,objectId,value,string.Empty,initialization);
        }

        // Time / calendar / climate.
        N("time","step",EawHourlyTraceScope.Global,step,"1");
        N("time","month",EawHourlyTraceScope.Global,timestamp.Month,"1");
        N("time","source_hour",EawHourlyTraceScope.Global,operating.SourceHour1To24,"1");
        T("time","day_type",EawHourlyTraceScope.Global,operating.DayType.ToString());
        T("time","phase",EawHourlyTraceScope.Global,initialization?"INITIALIZATION":"REPORTING");
        N("climate","outdoor_air_c",EawHourlyTraceScope.Global,sample.DryBulbTemperatureC,"degC");
        if(sample.DirectNormalIrradianceWm2 is { } dni)N("climate","dni_wm2",EawHourlyTraceScope.Global,dni,"W/m2");
        if(sample.DiffuseHorizontalIrradianceWm2 is { } dhi)N("climate","dhi_wm2",EawHourlyTraceScope.Global,dhi,"W/m2");
        if(sample.GlobalHorizontalIrradianceWm2 is { } ghi)N("climate","ghi_wm2",EawHourlyTraceScope.Global,ghi,"W/m2");
        if(sample.RelativeHumidityFraction is { } rh)N("climate","relative_humidity_fraction",EawHourlyTraceScope.Global,rh,"1");
        N("climate","solar_altitude_deg",EawHourlyTraceScope.Global,materialization.SolarHeightDegrees[step],"deg");
        if(materialization.SolarAzimuthDegrees.Count>step && materialization.SolarAzimuthDegrees[step] is { } az)N("climate","solar_azimuth_deg",EawHourlyTraceScope.Global,az,"deg");

        // Use/profile ownership and materialized schedules.
        T("schedule","operating_profile_id",EawHourlyTraceScope.Zone,materialization.ResolvedModel.OperatingContextByZoneId[zoneId].OperatingProfile.Id);
        N("schedule","occupancy_factor",EawHourlyTraceScope.Zone,operating.OccupancyFactor,"1");
        N("schedule","appliance_factor",EawHourlyTraceScope.Zone,operating.ApplianceFactor,"1");
        N("schedule","lighting_factor",EawHourlyTraceScope.Zone,operating.LightingFactor,"1");
        N("schedule","ventilation_runtime_factor",EawHourlyTraceScope.Zone,ventilationOperating.VentilationRuntimeFactor??airflow.RuntimeFactor,"1");
        N("setpoint","heating_c",EawHourlyTraceScope.Zone,one.Boundary.HeatingSetpointCelsius[0],"degC");
        N("setpoint","cooling_c",EawHourlyTraceScope.Zone,one.Boundary.CoolingSetpointCelsius[0],"degC");

        // Physical internal gains. Process electricity is kept separate unless a separate heat owner exists.
        var people=coupledPerson is null?floorArea*(operating.OccupantsDryGainWm2??0d):
            coupledPerson.Human.ConvectiveGainW+coupledPerson.Human.RadiantGainW;
        var equipment=floorArea*(operating.AppliancesGainWm2??0d);
        var lightingBase=materialization.BaseLightingHeatGainWattsByZoneId.TryGetValue(zoneId,out var lb)?lb[step]:floorArea*(operating.LightingGainWm2??0d);
        var process=materialization.ProcessElectricalPowerWattsByZoneId.TryGetValue(zoneId,out var pp)?pp[step]:floorArea*(operating.ProcessElectricalPowerWm2??0d);
        var baseInternal=solverFrame?.BaseInternalHeatGainsWatts??one.Boundary.InternalHeatGainsWatts[0];
        var resolvedInternal=solverFrame?.ResolvedInternalHeatGainsWatts??baseInternal;
        var lightingResolved=resolvedInternal-equipment-(coupledPerson is null?people:0d);
        N("gains","people_w",EawHourlyTraceScope.Zone,people,"W");
        N("gains","equipment_w",EawHourlyTraceScope.Zone,equipment,"W");
        N("gains","lighting_base_w",EawHourlyTraceScope.Zone,lightingBase,"W");
        N("gains","lighting_resolved_w",EawHourlyTraceScope.Zone,lightingResolved,"W");
        N("gains","process_electric_w",EawHourlyTraceScope.Zone,process,"W");
        N("gains","internal_base_w",EawHourlyTraceScope.Zone,baseInternal,"W");
        N("gains","internal_resolved_w",EawHourlyTraceScope.Zone,resolvedInternal,"W");
        if(coupledPerson is { } humanHour)
        {
            N("gains","moisture_production_gh",EawHourlyTraceScope.Zone,1000d*(humanHour.NonHumanWaterKgH+humanHour.Human.WaterVaporKgH),"g/h");
            N("gains","people_convective_w",EawHourlyTraceScope.Zone,humanHour.Human.ConvectiveGainW,"W");
            N("gains","people_radiant_w",EawHourlyTraceScope.Zone,humanHour.Human.RadiantGainW,"W");
            N("gains","people_latent_w",EawHourlyTraceScope.Zone,humanHour.Human.LatentHeatW,"W");
            N("gains","people_body_storage_residual_w",EawHourlyTraceScope.Zone,humanHour.Human.BodyStorageResidualW,"W");
            N("gains","people_metabolic_after_work_w",EawHourlyTraceScope.Zone,humanHour.Human.MetabolicHeatAfterWorkW,"W");
            N("gains","people_moisture_kgh",EawHourlyTraceScope.Zone,humanHour.Human.WaterVaporKgH,"kg/h");
            N("gains","people_clothing_clo",EawHourlyTraceScope.Zone,humanHour.Human.MeanClothingClo,"clo");
            N("gains","people_air_velocity_ms",EawHourlyTraceScope.Zone,humanHour.Human.RelativeAirVelocityMS,"m/s");
            N("gains","indoor_relative_humidity_percent",EawHourlyTraceScope.Zone,humanHour.RelativeHumidityPercent,"%");
            N("gains","coupled_human_iterations",EawHourlyTraceScope.Zone,humanHour.Iterations,"1");
            T("gains","people_heat_moisture_source",EawHourlyTraceScope.Zone,"WP013-R2:MODEL:SIA-ISO7730:REPLACEMENT");
        }
        else if(operating.MoistureProductionGm2h is { } moisture)
            N("gains","moisture_production_gh",EawHourlyTraceScope.Zone,floorArea*moisture,"g/h");
        if(operating.Co2ProductionLm2h is { } co2)N("gains","co2_production_lh",EawHourlyTraceScope.Zone,floorArea*co2,"L/h");
        if(lightingController is not null)
        {
            N("lighting","resolved_factor",EawHourlyTraceScope.Zone,lightingController.LastResolvedFactor,"1");
            N("lighting","baseline_factor",EawHourlyTraceScope.Zone,lightingController.LastBaselineFactor,"1");
            N("lighting","adjusted",EawHourlyTraceScope.Zone,lightingController.LastAdjusted?1d:0d,"bool");
            if(lightingController.LastCurrentVisibleTransmittance is { } tv)N("lighting","current_tau_v",EawHourlyTraceScope.Zone,tv,"1");
            if(lightingController.LastDeskIlluminanceLux is { } desk)N("lighting","daylight_desk_lux",EawHourlyTraceScope.Zone,desk,"lx");
            if(lightingController.LastArtificialIlluminanceLux is { } artificial)N("lighting","artificial_desk_lux",EawHourlyTraceScope.Zone,artificial,"lx");
        }

        // Ventilation runtime and same-hour thermal effect.
        var scheduled=materialization.ScheduledVentilationAirflowCubicMetresPerSecondByZoneId.TryGetValue(zoneId,out var scheduledSeries)?scheduledSeries[step]:actualAirflowCubicMetresPerSecond;
        N("ventilation","design_m3s",EawHourlyTraceScope.Zone,system.MechanicalOutdoorAirflowCubicMetresPerSecond??scheduled,"m3/s");
        N("ventilation","scheduled_m3s",EawHourlyTraceScope.Zone,scheduled,"m3/s");
        N("ventilation","actual_m3s",EawHourlyTraceScope.Zone,actualAirflowCubicMetresPerSecond,"m3/s");
        N("ventilation","mechanical_active",EawHourlyTraceScope.Zone,airflow.MechanicalRuntimeActive?1d:0d,"bool");
        N("ventilation","night_active",EawHourlyTraceScope.Zone,airflow.NightVentilationActive?1d:0d,"bool");
        N("ventilation","supply_air_c",EawHourlyTraceScope.Zone,supplyAirTemperatureCelsius,"degC");
        N("ventilation","return_air_previous_c",EawHourlyTraceScope.Zone,previousReturnAirTemperatureCelsius,"degC");
        N("ventilation","heat_recovery_active",EawHourlyTraceScope.Zone,supplyControl.HeatRecoveryActive?1d:0d,"bool");
        N("ventilation","heat_recovery_bypassed",EawHourlyTraceScope.Zone,supplyControl.HeatRecoveryBypassed?1d:0d,"bool");
        if(system.SensibleHeatRecoveryEfficiency is { } eta)N("ventilation","heat_recovery_efficiency",EawHourlyTraceScope.Zone,eta,"1");
        N("ventilation","hve_wk",EawHourlyTraceScope.Zone,ventilationHeatTransferCoefficientWattsPerKelvin,"W/K");
        N("ventilation","heat_flow_w",EawHourlyTraceScope.Zone,ventilationHeatTransferCoefficientWattsPerKelvin*(supplyAirTemperatureCelsius-result.AirTemperatureCelsius[0]),"W");
        T("ventilation","runtime_source",EawHourlyTraceScope.Zone,airflow.Source);
        T("ventilation","supply_source",EawHourlyTraceScope.Zone,supplyControl.Source);

        // Thermal/load state and capacity behaviour.
        N("thermal","free_float_op_c",EawHourlyTraceScope.Zone,result.FreeFloatingOperativeTemperatureCelsius![0],"degC");
        N("thermal","operative_c",EawHourlyTraceScope.Zone,result.OperativeTemperatureCelsius[0],"degC");
        N("thermal","air_c",EawHourlyTraceScope.Zone,result.AirTemperatureCelsius[0],"degC");
        N("thermal","mrt_c",EawHourlyTraceScope.Zone,result.MeanRadiantTemperatureCelsius[0],"degC");
        var delivered=result.SignedLoadWatts[0];var required=solverFrame?.RequiredSignedIdealLoadWatts??delivered;
        N("load","required_signed_w",EawHourlyTraceScope.Zone,required,"W");
        N("load","signed_w",EawHourlyTraceScope.Zone,delivered,"W");
        N("load","heating_w",EawHourlyTraceScope.Zone,Math.Max(0d,delivered),"W");
        N("load","cooling_w",EawHourlyTraceScope.Zone,Math.Max(0d,-delivered),"W");
        N("load","maximum_heating_w",EawHourlyTraceScope.Zone,one.Zone.MaximumHeatingPowerWatts,"W");
        N("load","maximum_cooling_w",EawHourlyTraceScope.Zone,one.Zone.MaximumCoolingPowerWatts,"W");
        N("load","capacity_clipping_active",EawHourlyTraceScope.Zone,solverFrame?.CapacityClippingActive==true?1d:0d,"bool");

        if(solverFrame is not null)
        {
            var b=solverFrame.AirNodeBalance;
            N("balance","thermal_bridges_w",EawHourlyTraceScope.Zone,b.ThermalBridgesWatts,"W");
            N("balance","ventilation_w",EawHourlyTraceScope.Zone,b.VentilationWatts,"W");
            N("balance","surface_convection_w",EawHourlyTraceScope.Zone,b.SurfaceConvectionWatts,"W");
            N("balance","internal_convective_w",EawHourlyTraceScope.Zone,b.InternalConvectiveGainsWatts,"W");
            N("balance","solar_convective_w",EawHourlyTraceScope.Zone,b.SolarConvectiveGainsWatts,"W");
            N("balance","storage_w",EawHourlyTraceScope.Zone,b.InternalEnvironmentStorageWatts,"W");
            N("balance","hvac_w",EawHourlyTraceScope.Zone,b.HvacConvectiveWatts,"W");
            N("balance","avf_w",EawHourlyTraceScope.Zone,b.AvfZoneConvectiveWatts,"W");
            N("balance","residual_w",EawHourlyTraceScope.Zone,b.ResidualWatts,"W");

            foreach(var element in solverFrame.Elements.Values.OrderBy(x=>x.ElementId,StringComparer.Ordinal))
            {
                var objectId=TraceObjectId(element.ElementId);
                var scope=element.Kind==Iso52016ElementKind.TransparentExterior?EawHourlyTraceScope.Opening:EawHourlyTraceScope.Surface;
                N("surface","incident_irradiance_wm2",scope,element.IncidentSolarIrradianceWattsPerSquareMetre,"W/m2",objectId);
                N("surface","transmitted_solar_w",scope,element.TransmittedSolarWatts,"W",objectId);
                N("surface","absorbed_solar_w",scope,element.AbsorbedSolarWatts,"W",objectId);
                N("surface","inside_temperature_c",scope,element.InsideSurfaceTemperatureCelsius,"degC",objectId);
                T("control","physical_state_id",EawHourlyTraceScope.Control,element.PhysicalStateId,objectId);
                if(element.CurrentThermalTransmittanceWattsPerSquareMetreKelvin is { } u)N("control","current_u_wm2k",EawHourlyTraceScope.Control,u,"W/m2K",objectId);
                if(element.CurrentTotalSolarEnergyTransmittance is { } g)N("control","current_g",EawHourlyTraceScope.Control,g,"1",objectId);
                if(element.CurrentDirectSolarTransmittance is { } tau)N("control","current_tau_solar",EawHourlyTraceScope.Control,tau,"1",objectId);
                if(element.CurrentDaylightTransmittance is { } tauv)N("control","current_tau_v",EawHourlyTraceScope.Control,tauv,"1",objectId);
                for(var node=0;node<element.NodeTemperaturesCelsius.Count;node++)N("node","temperature_c",EawHourlyTraceScope.ThermalNode,element.NodeTemperaturesCelsius[node],"degC",objectId,node+1);
                if(element.Avf is { } avf)
                {
                    T("avf","mode",EawHourlyTraceScope.Control,avf.AvfModeIdentifier,objectId);
                    N("avf","airflow_m3s",EawHourlyTraceScope.Control,avf.VentilationAirFlowRateCubicMetresPerSecond,"m3/s",objectId);
                    N("avf","zone_heat_w",EawHourlyTraceScope.Control,avf.AdditionalZoneConvectiveHeatWatts,"W",objectId);
                    N("avf","auxiliary_electric_w",EawHourlyTraceScope.Control,avf.AuxiliaryElectricPowerWatts,"W",objectId);
                    if(avf.CavityAirTemperatureCelsius is { } ct)N("avf","cavity_air_c",EawHourlyTraceScope.Control,ct,"degC",objectId);
                    if(avf.CavityAirVelocityMetresPerSecond is { } cv)N("avf","cavity_velocity_ms",EawHourlyTraceScope.Control,cv,"m/s",objectId);
                    if(avf.PressureDifferencePascals is { } dp)N("avf","pressure_difference_pa",EawHourlyTraceScope.Control,dp,"Pa",objectId);
                    T("avf","physics_provider",EawHourlyTraceScope.Control,avf.PhysicsProviderId,objectId);
                }
            }

            if(solverFrame.DetailedConvergence is { } convergence)
            {
                N("solver","convergence_attempts",EawHourlyTraceScope.Diagnostic,convergence.Attempts.Count,"1");
                N("solver","property_iterations",EawHourlyTraceScope.Diagnostic,convergence.Attempts.Sum(x=>x.PropertyIterations),"1");
                N("solver","converged",EawHourlyTraceScope.Diagnostic,convergence.Attempts.All(x=>x.Converged)?1d:0d,"bool");
                N("solver","maximum_property_change",EawHourlyTraceScope.Diagnostic,convergence.Attempts.Select(x=>x.MaxAbsolutePropertyChangeSameUnit).DefaultIfEmpty(0d).Max(),"same-unit");
            }
        }

        // ISO 52016-3 controller decision state is retained only when this hour actually executed the controller.
        if(controlsExecuted)
        {
            foreach(var control in adaptiveControls)
            {
                var c=control.LastControlTrace;if(c is null)continue;var id=control.Definition.ControlId;
                T("control","decision_id",EawHourlyTraceScope.Control,c.DecisionId,id);
                T("control","day",EawHourlyTraceScope.Control,c.Modes.DayMode,id);
                T("control","hc",EawHourlyTraceScope.Control,c.Modes.HcMode,id);
                T("control","tint",EawHourlyTraceScope.Control,c.Modes.TintMode,id);
                T("control","rad",EawHourlyTraceScope.Control,c.Modes.RadMode,id);
                T("control","occ",EawHourlyTraceScope.Control,c.Modes.OccupancyMode,id);
                T("control","glare",EawHourlyTraceScope.Control,c.Modes.GlareMode,id);
                T("control","daylight",EawHourlyTraceScope.Control,c.Modes.DaylightMode,id);
                T("control","hflow",EawHourlyTraceScope.Control,c.Modes.HeatFlowMode,id);
                if(c.ReferenceDecision is { } decision)
                {
                    N("control","state_number",EawHourlyTraceScope.Control,decision.StateNumber,"1",id);
                    N("control","state_extension",EawHourlyTraceScope.Control,decision.StateExtensionNumber,"1",id);
                    T("control","reference_state",EawHourlyTraceScope.Control,decision.StateIdentifier,id);
                    T("control","selection_rule",EawHourlyTraceScope.Control,decision.SelectionRule,id);
                }
            }
            foreach(var control in avfControls)
            {
                var c=control.LastAvfTrace;if(c is null)continue;var id=control.Definition.ControlId;
                T("avf","table34_rule",EawHourlyTraceScope.Control,c.Table34RuleId,id);
                T("avf","main_function",EawHourlyTraceScope.Control,c.MainFunction,id);
                T("avf","mode",EawHourlyTraceScope.Control,c.AvfModeIdentifier,id);
            }
        }
    }

    private static string TraceObjectId(string elementId)
    {
        if(string.IsNullOrWhiteSpace(elementId))return string.Empty;
        var colon=elementId.IndexOf(':');return colon>=0&&colon<elementId.Length-1?elementId[(colon+1)..]:elementId;
    }


    private static IReadOnlyDictionary<string,IReadOnlyList<EawAdaptiveRuntimeState>> PrepareAdaptiveControls(
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<EawAdaptiveControlDefinition>? controls,
        List<string> diagnostics)
    {
        if(controls is null||controls.Count==0)return new Dictionary<string,IReadOnlyList<EawAdaptiveRuntimeState>>(StringComparer.Ordinal);
        var result=new Dictionary<string,List<EawAdaptiveRuntimeState>>(StringComparer.Ordinal);
        var elementOwners=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var raw in controls)
        {
            raw.Validate();var control=raw.RestrictToElement();
            var owners=materialization.InputsByZoneId.Where(kv=>kv.Value.Elements.Any(e=>string.Equals(e.ElementId,control.ElementId,StringComparison.Ordinal))).Select(kv=>kv.Key).ToArray();
            if(owners.Length!=1)throw new InvalidOperationException($"Stage-E Adaptive Control '{control.ControlId}' element '{control.ElementId}' resolves to {owners.Length} zones; exactly one ISO 52016-1 zone owner is required.");
            var zoneId=owners[0];
            var element=materialization.InputsByZoneId[zoneId].Elements.Single(e=>string.Equals(e.ElementId,control.ElementId,StringComparison.Ordinal));
            if(element.Kind!=Iso52016ElementKind.TransparentExterior)throw new InvalidOperationException($"Stage-E controlled element '{control.ElementId}' must be TransparentExterior.");
            if(!elementOwners.TryAdd(control.ElementId,control.ControlId))throw new InvalidOperationException($"Adaptive element '{control.ElementId}' is owned by more than one Stage-E control ({elementOwners[control.ElementId]}, {control.ControlId}).");
            if(!result.TryGetValue(zoneId,out var list)){list=new();result[zoneId]=list;}list.Add(new(control));
        }
        foreach(var (zoneId,list) in result)
        {
            var models=list.Select(x=>x.Definition.ElementModel).Distinct().ToArray();
            if(models.Length>1)throw new NotSupportedException($"Stage-E zone {zoneId} mixes simplified and detailed adaptive products. ISO 52016-1 currently permits one interactive transparent-state owner per zone solve; mixed-model composite control fails closed.");
            diagnostics.Add($"STAGE_E_E2_CONTROL_OWNERSHIP:{zoneId}:controls={list.Count};model={models[0]};signals=RUNTIME_AUTO;raw-signal-input=NONE.");
        }
        return result.ToDictionary(x=>x.Key,x=>(IReadOnlyList<EawAdaptiveRuntimeState>)x.Value,StringComparer.Ordinal);
    }

    private static IReadOnlyDictionary<string,IReadOnlyList<EawAvfRuntimeState>> PrepareAvfControls(
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<EawAvfControlDefinition>? controls,
        List<string> diagnostics)
    {
        if(controls is null||controls.Count==0)return new Dictionary<string,IReadOnlyList<EawAvfRuntimeState>>(StringComparer.Ordinal);
        var result=new Dictionary<string,List<EawAvfRuntimeState>>(StringComparer.Ordinal);
        var elementOwners=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var control in controls)
        {
            control.Validate();
            var owners=materialization.InputsByZoneId.Where(kv=>kv.Value.Elements.Any(e=>string.Equals(e.ElementId,control.ElementId,StringComparison.Ordinal))).Select(kv=>kv.Key).ToArray();
            if(owners.Length!=1)throw new InvalidOperationException($"Stage-E Active Facade Control '{control.ControlId}' element '{control.ElementId}' resolves to {owners.Length} zones; exactly one ISO 52016-1 zone owner is required.");
            var zoneId=owners[0];
            var element=materialization.InputsByZoneId[zoneId].Elements.Single(e=>string.Equals(e.ElementId,control.ElementId,StringComparison.Ordinal));
            if(element.Kind!=Iso52016ElementKind.TransparentExterior)throw new InvalidOperationException($"Stage-E AVF controlled element '{control.ElementId}' must be TransparentExterior.");
            if(!elementOwners.TryAdd(control.ElementId,control.ControlId))throw new InvalidOperationException($"AVF element '{control.ElementId}' is owned by more than one Stage-E control ({elementOwners[control.ElementId]}, {control.ControlId}).");
            if(!result.TryGetValue(zoneId,out var list)){list=new();result[zoneId]=list;}list.Add(new(control));
        }
        foreach(var (zoneId,list) in result)diagnostics.Add($"STAGE_E_E4_AVF_CONTROL_OWNERSHIP:{zoneId}:controls={list.Count};signals=RUNTIME_AUTO;Table34=RUNTIME;raw-signal-input=NONE.");
        return result.ToDictionary(x=>x.Key,x=>(IReadOnlyList<EawAvfRuntimeState>)x.Value,StringComparer.Ordinal);
    }

    private static IReadOnlyDictionary<string,IReadOnlyList<EawSimpleSolarProtectionRuntimeState>> PrepareSimpleSolarProtectionControls(
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyDictionary<string,IReadOnlyList<EawAdaptiveRuntimeState>> adaptiveByZone,
        IReadOnlyDictionary<string,IReadOnlyList<EawAvfRuntimeState>> avfByZone,
        List<string> diagnostics)
    {
        var result=new Dictionary<string,List<EawSimpleSolarProtectionRuntimeState>>(StringComparer.Ordinal);
        var model=materialization.ResolvedModel;
        foreach(var opening in model.BuildingModel.Openings.OrderBy(x=>x.OpeningId,StringComparer.Ordinal))
        {
            var ov=model.ConstructionContext.WindowOverride(opening.OpeningId);
            if(ov is null || string.Equals(ov.SolarProtectionType,"NONE",StringComparison.OrdinalIgnoreCase))continue;
            var mode=EawSimpleSolarProtectionReferenceControl.Normalize(ov.SolarProtectionHourlyControl);
            if(mode==EawSimpleSolarProtectionReferenceControl.Off)continue;
            if(ov.ActivatedSolarEnergyTransmittance is null)
                throw new InvalidOperationException($"Direct hourly Solar Protection on opening '{opening.OpeningId}' requires a resolved active-state gTot.");
            if(!materialization.InputsByZoneId.TryGetValue(opening.ZoneId,out var input))
                throw new InvalidOperationException($"Opening '{opening.OpeningId}' zone '{opening.ZoneId}' has no ISO 52016 hourly input.");
            var elementId=$"WIN:{opening.OpeningId}";
            var element=input.Elements.SingleOrDefault(x=>string.Equals(x.ElementId,elementId,StringComparison.Ordinal));
            if(element is null)continue; // non-exterior/non-thermal opening; materializer already owns topology.

            if(avfByZone.ContainsKey(opening.ZoneId))
            {
                diagnostics.Add($"HOURLY_SIMPLE_SOLAR_PROTECTION_SUPERSEDED:{opening.OpeningId}: Stage-E AVF detailed control owns the transparent-state seam for zone {opening.ZoneId}; ordinary direct control {mode} is not executed.");
                continue;
            }
            if(adaptiveByZone.TryGetValue(opening.ZoneId,out var advanced))
            {
                if(advanced.Any(x=>x.Definition.ElementModel==Iso52016Part3AdaptiveElementModel.Detailed))
                {
                    diagnostics.Add($"HOURLY_SIMPLE_SOLAR_PROTECTION_SUPERSEDED:{opening.OpeningId}: detailed Stage-E / ISO 52016-3 control owns the transparent-state seam for zone {opening.ZoneId}; ordinary direct control {mode} is not executed.");
                    continue;
                }
                if(advanced.Any(x=>string.Equals(x.Definition.ElementId,elementId,StringComparison.Ordinal)))
                {
                    diagnostics.Add($"HOURLY_SIMPLE_SOLAR_PROTECTION_SUPERSEDED:{opening.OpeningId}: explicit Stage-E / ISO 52016-3 control owns element {elementId}; ordinary direct control {mode} is not executed.");
                    continue;
                }
            }

            if(!result.TryGetValue(opening.ZoneId,out var list)){list=new();result[opening.ZoneId]=list;}
            list.Add(new EawSimpleSolarProtectionRuntimeState(opening.OpeningId,element,ov));
            diagnostics.Add($"HOURLY_SIMPLE_SOLAR_PROTECTION_OWNERSHIP:{opening.ZoneId}:{opening.OpeningId}:element={elementId};mode={mode};base=OPEN;active=gTot:{ov.ActivatedSolarEnergyTransmittance.Value:R};Stage-E priority=HIGHER.");
        }
        return result.ToDictionary(x=>x.Key,x=>(IReadOnlyList<EawSimpleSolarProtectionRuntimeState>)x.Value,StringComparer.Ordinal);
    }

    private static EawSimpleSolarProtectionHourController BuildSimpleSolarProtectionHourController(
        Iso52016HourlySolverInput one,
        IReadOnlyList<EawSimpleSolarProtectionRuntimeState> controls,
        bool previewOnly=false)
    {
        var rows=new List<(EawSimpleSolarProtectionRuntimeState State,double Irradiance)>();
        foreach(var state in controls)
        {
            var element=one.Elements.Single(x=>string.Equals(x.ElementId,state.ElementId,StringComparison.Ordinal));
            if(!one.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre.TryGetValue(element.SolarOrientationId,out var series) || series.Count!=1)
                throw new InvalidOperationException($"Simplified hourly Solar Protection element '{state.ElementId}' requires one current incident-plane irradiance value for orientation '{element.SolarOrientationId}'.");
            rows.Add((state,series[0]));
        }
        return new EawSimpleSolarProtectionHourController(rows,previewOnly);
    }

    private static Iso52016HourlySolverResult ExecuteSimpleSolarProtectionHour(
        Iso52016HourlySolverInput one,
        IReadOnlyList<EawSimpleSolarProtectionRuntimeState> controls)
        => Iso52016HourlySolver.Calculate(one with{InteractiveTransparentStateController=BuildSimpleSolarProtectionHourController(one,controls)});

    private static Iso52016HourlySolverResult ExecuteActivelyVentilatedFacadeHour(
        EawIso52016HourlyMaterialization materialization,
        string zoneId,
        int globalStep,
        Iso52016HourlySolverInput one,
        IReadOnlyList<EawAvfRuntimeState> controls)
    {
        var operating=materialization.OperatingStatesByZoneId[zoneId][globalStep];
        var solarHeight=materialization.SolarHeightDegrees[globalStep];
        var pairs=new List<(EawAvfRuntimeState State,Iso52016Part3AvfInteractiveController Controller,Iso52016Part3HourlyControlSignal Signal)>();
        foreach(var state in controls)
        {
            var def=state.Definition;
            var element=one.Elements.Single(x=>string.Equals(x.ElementId,def.ElementId,StringComparison.Ordinal));
            var irr=one.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[element.SolarOrientationId][0];
            var signal=state.MaterializeSignal(solarHeight,irr,operating.OccupancyFactor);
            var plan=new Iso52016Part3AvfControlPlan(
                def.StateCatalog,new[]{signal},def.PreferredModeByTable34RuleId,null,
                def.PropertyConvergenceToleranceSameUnit,def.MaximumPropertyIterations,
                def.NeutralModeIdentifier,false);
            var controller=new Iso52016Part3AvfInteractiveController(plan);
            pairs.Add((state,controller,signal));
        }
        var composite=new EawAvfCompositeController(pairs.Select(x=>x.Controller).ToArray());
        var result=Iso52016HourlySolver.Calculate(one with{InteractiveDetailedTransparentStateController=composite});
        foreach(var pair in pairs)
        {
            var trace=pair.Controller.Trace.Single();
            if(pair.Signal.RadMode is "RL" or "RH")pair.State.PreviousRadiationMode=pair.Signal.RadMode;
            pair.State.LastTable34RuleId=trace.Table34RuleId;
            pair.State.LastAvfMode=trace.AvfModeIdentifier;
            pair.State.LastAvfTrace=trace;
            pair.State.ControlledHours++;
        }
        return result;
    }

    private static Iso52016HourlySolverResult ExecuteAdaptiveEnvelopeHour(
        EawIso52016HourlyMaterialization materialization,
        string zoneId,
        int globalStep,
        Iso52016HourlySolverInput one,
        IReadOnlyList<EawAdaptiveRuntimeState> controls,
        IReadOnlyList<EawSimpleSolarProtectionRuntimeState> simpleSolarControls)
    {
        var operating=materialization.OperatingStatesByZoneId[zoneId][globalStep];
        var solarHeight=materialization.SolarHeightDegrees[globalStep];
        var models=controls.Select(x=>x.Definition.ElementModel).Distinct().ToArray();
        if(models.Length!=1)throw new NotSupportedException("Mixed simplified/detailed Stage-E controls are not executable in one ISO 52016-1 zone solve.");
        if(models[0]==Iso52016Part3AdaptiveElementModel.Simplified)
        {
            var pairs=new List<(EawAdaptiveRuntimeState State,Iso52016Part3InteractiveController Controller)>();
            foreach(var state in controls)
            {
                var def=state.Definition;var element=one.Elements.Single(x=>string.Equals(x.ElementId,def.ElementId,StringComparison.Ordinal));
                var irr=one.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[element.SolarOrientationId][0];
                var signal=state.MaterializeSignal(solarHeight,irr,operating.OccupancyFactor,null);
                var plan=new Iso52016Part3AdaptiveControlPlan(def.Settings,def.SimplifiedStateCatalog!,new[]{signal},state.PreviousStateNumber,state.PreviousRadiationMode);
                pairs.Add((state,new Iso52016Part3InteractiveController(plan)));
            }
            var owners=new List<IIso52016HourlyTransparentStateController>(pairs.Select(x=>(IIso52016HourlyTransparentStateController)x.Controller));
            if(simpleSolarControls.Count>0)owners.Add(BuildSimpleSolarProtectionHourController(one,simpleSolarControls));
            var composite=new EawSimplifiedCompositeController(owners);
            var r=Iso52016HourlySolver.Calculate(one with{InteractiveTransparentStateController=composite});
            foreach(var pair in pairs)
            {
                var trace=pair.Controller.Trace.Single();
                pair.State.PreviousStateNumber=trace.ReferenceDecision?.StateNumber??pair.State.Definition.Settings.PassiveStateNumber;
                pair.State.PreviousStateExtensionNumber=trace.ReferenceDecision?.StateExtensionNumber??pair.State.Definition.Settings.PassiveStateExtensionNumber;
                if(trace.Modes.RadMode is "RL" or "RH")pair.State.PreviousRadiationMode=trace.Modes.RadMode;
                pair.State.LastControlTrace=trace;
                pair.State.ControlledHours++;
            }
            return r;
        }
        var detailedPairs=new List<(EawAdaptiveRuntimeState State,Iso52016Part3DetailedInteractiveController Controller)>();
        foreach(var state in controls)
        {
            var def=state.Definition;var element=one.Elements.Single(x=>string.Equals(x.ElementId,def.ElementId,StringComparison.Ordinal));
            var irr=one.Boundary.IncidentSolarIrradianceByOrientationWattsPerSquareMetre[element.SolarOrientationId][0];
            var signal=state.MaterializeSignal(solarHeight,irr,operating.OccupancyFactor,null);
            var initialState=state.PreviousStateNumber??1;var initialExt=state.PreviousStateExtensionNumber;
            var plan=new Iso52016Part3DetailedAdaptiveControlPlan(def.Settings,def.DetailedStateCatalog!,new[]{signal},state.PreviousStateNumber,state.PreviousRadiationMode,initialState,initialExt);
            detailedPairs.Add((state,new Iso52016Part3DetailedInteractiveController(plan)));
        }
        var detailedComposite=new EawDetailedCompositeController(detailedPairs.Select(x=>x.Controller).ToArray());
        var result=Iso52016HourlySolver.Calculate(one with{InteractiveDetailedTransparentStateController=detailedComposite});
        foreach(var pair in detailedPairs)
        {
            var trace=pair.Controller.Trace.Single();
            pair.State.PreviousStateNumber=trace.ReferenceDecision?.StateNumber??pair.State.Definition.Settings.PassiveStateNumber;
            pair.State.PreviousStateExtensionNumber=trace.ReferenceDecision?.StateExtensionNumber??pair.State.Definition.Settings.PassiveStateExtensionNumber;
            if(trace.Modes.RadMode is "RL" or "RH")pair.State.PreviousRadiationMode=trace.Modes.RadMode;
            pair.State.LastControlTrace=trace;
            pair.State.ControlledHours++;
        }
        return result;
    }

    private static Dictionary<string,double[]> NewSeries(IReadOnlyDictionary<string,Iso52016HourlySolverInput> inputs,int n)=>inputs.Keys.ToDictionary(x=>x,_=>new double[n],StringComparer.Ordinal);
    private static IEnumerable<(double H,double T)> Incoming(EawInterzoneCoupling i,string receiver,IReadOnlyDictionary<string,double> currentAir)
    {
        if(receiver==i.ZoneB&&i.VentilationHeatTransferCoefficientAToBWattsPerKelvin>0){if(!currentAir.TryGetValue(i.ZoneA,out var t))throw new InvalidOperationException($"Annex-D execution order did not solve source zone {i.ZoneA} before receiver {i.ZoneB}.");yield return(i.VentilationHeatTransferCoefficientAToBWattsPerKelvin,t);}
        if(receiver==i.ZoneA&&i.VentilationHeatTransferCoefficientBToAWattsPerKelvin>0){if(!currentAir.TryGetValue(i.ZoneB,out var t))throw new InvalidOperationException($"Annex-D execution order did not solve source zone {i.ZoneB} before receiver {i.ZoneA}.");yield return(i.VentilationHeatTransferCoefficientBToAWattsPerKelvin,t);}
    }
}
