using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Adapts Grasshopper EAW system-authoring objects to the country-neutral hourly system-ownership contract.</summary>
internal static class EawHourlySystemOwnershipAdapter
{
    public static EawHourlySystemOwnershipSet Resolve(EawBuildingSystems systems, BuildingModelSnapshot model, IReadOnlyDictionary<string,EawUseContextDefinition>? useByZoneId = null, IReadOnlyDictionary<string,double>? terminalFlow = null)
    {
        ArgumentNullException.ThrowIfNull(systems);
        ArgumentNullException.ThrowIfNull(model);
        var diagnostics=new List<string>();
        var zoneMap=model.Zones.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);

        var heatingByZone=IndexByZone(
            systems.Heating.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!),
            x=>x.ZoneIds.Select(z=>z.Value),"HEATING",diagnostics);
        var coolingByZone=IndexByZone(
            systems.Cooling.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!),
            x=>x.ZoneIds.Select(z=>z.Value),"COOLING",diagnostics);
        var lightingByZone=IndexByZone(
            systems.Lighting.Where(x=>!x.IsPlaceholder&&x.Definition is not null).Select(x=>x.Definition!),
            x=>new[]{x.H5059.ZoneId.Value},"LIGHTING",diagnostics,allowMultiple:true);
        var rltByZone=IndexByZone(
            systems.Rlt.Where(x=>!x.IsPlaceholder&&x.Data is not null).Select(x=>x.Data!),
            x=>x.ZoneIds.Select(z=>z.Value),"VENTILATION_RLT",diagnostics);

        var sharedFlows=VentilationSourceBinding.SharedDesignFlows(systems);
        var ventByZone=new Dictionary<string,List<VentilationDefinition>>(StringComparer.Ordinal);
        foreach(var v in systems.Ventilation.Where(x=>!x.IsPlaceholder&&x.CoreVentilation is not null).Select(x=>x.CoreVentilation!))
        {
            foreach(var z in v.ZoneIds)
            {
                if(!ventByZone.TryGetValue(z.Value,out var list)) ventByZone[z.Value]=list=new List<VentilationDefinition>();
                list.Add(v);
            }
        }

        var zoneSelections=systems.ZoneSubsystemSelections
            .Where(x=>!string.IsNullOrWhiteSpace(x.ZoneId))
            .GroupBy(x=>x.ZoneId,StringComparer.Ordinal)
            .ToDictionary(g=>g.Key,g=>g.Last(),StringComparer.Ordinal);

        var owners=new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal);
        foreach(var zone in model.Zones.OrderBy(x=>x.ZoneId,StringComparer.Ordinal))
        {
            var local=new List<string>();
            var heating=SingleOwner(heatingByZone,zone.ZoneId,"HEATING",diagnostics);
            var cooling=SingleOwner(coolingByZone,zone.ZoneId,"COOLING",diagnostics);
            var rlt=SingleOwner(rltByZone,zone.ZoneId,"VENTILATION_RLT",diagnostics);
            lightingByZone.TryGetValue(zone.ZoneId,out var lightingDefinitions);
            var stageD=systems.TechnicalSystemSelections;
            zoneSelections.TryGetValue(zone.ZoneId,out var zoneSelection);
            var heatingSelection=zoneSelection?.Heating??stageD?.Heating;
            var coolingSelection=zoneSelection?.Cooling??stageD?.Cooling;
            var ventilationSelection=zoneSelection?.Ventilation??stageD?.Ventilation;
            var heatingPreset=heatingSelection?.Mode==EawSubsystemAuthoringMode.PresetReference ? heatingSelection.PresetId : null;
            var coolingPreset=coolingSelection?.Mode==EawSubsystemAuthoringMode.PresetReference ? coolingSelection.PresetId : null;
            var ventilationPreset=ventilationSelection?.Mode==EawSubsystemAuthoringMode.PresetReference ? ventilationSelection.PresetId : null;
            EawUseContextDefinition? useContext=null;
            if(useByZoneId is not null) useByZoneId.TryGetValue(zone.ZoneId,out useContext);

            VentilationDefinition? ventilation=null;
            if(ventByZone.TryGetValue(zone.ZoneId,out var defs))
            {
                if(defs.Count>1)
                {
                    diagnostics.Add($"ERROR:VENTILATION_OWNER_OVERLAP:{zone.ZoneId}:{defs.Count}");
                    ventilation=defs[0];
                }
                else ventilation=defs[0];
            }

            var mechanical=ventilation?.Mode==VentilationMode.Mechanical || rlt is not null || SystemPresetCatalog.IsMechanicalVentilation(ventilationPreset);
            double? qv=null;
            double? eta=null;
            var summerBypass=ventilation?.SummerBypassAvailable ?? false;
            if(ventilation?.Mode==VentilationMode.Mechanical)
            {
                if(ventilation.MechanicalAirFlowCubicMetresPerHour is not >0d)
                {
                    diagnostics.Add($"ERROR:MECHANICAL_AIRFLOW_MISSING:{zone.ZoneId}");
                }
                else
                {
                    qv=sharedFlows.TryGetValue(zone.ZoneId,out var sharedFlow)?sharedFlow:
                    AllocateAirflowByVolume(ventilation.MechanicalAirFlowCubicMetresPerHour.Value,ventilation.ZoneIds.Select(z=>z.Value),zone,zoneMap,diagnostics,"VENTILATION");
                    local.Add(sharedFlows.ContainsKey(zone.ZoneId)?"Physical AHU branch design flow from the shared ventilation roster.":
                        "Mechanical design airflow is authored by the connected custom Ventilation subsystem and allocated by served-zone volume.");
                }
                eta=ventilation.HeatRecoveryTemperatureEfficiency;
            }
            else if(rlt is not null)
            {
                if(rlt.DesignAirFlowCubicMetresPerHour is not >0d)
                    diagnostics.Add($"ERROR:MECHANICAL_AIRFLOW_MISSING:{zone.ZoneId}:CUSTOM_RLT_REQUIRES_DESIGN_FLOW");
                else
                    qv=AllocateAirflowByVolume(rlt.DesignAirFlowCubicMetresPerHour.Value,rlt.ZoneIds.Select(z=>z.Value),zone,zoneMap,diagnostics,"RLT");
                eta=rlt.HeatRecoveryFraction;
                summerBypass=true;
                local.Add("Mechanical design airflow is authored by the connected custom RLT subsystem. Systems does not synthesize a ventilation requirement.");
            }
            else if(SystemPresetCatalog.IsMechanicalVentilation(ventilationPreset))
            {
                if(useContext?.Profile is { } atUse)
                {
                    var n=atUse.RltAirChangePerHour ?? atUse.HygienicAirChangePerHour;
                    if(!double.IsFinite(n) || n<=0d || zone.VolumeM3<=0d)
                        diagnostics.Add($"ERROR:STAGED_VENTILATION_REQUIREMENT_INVALID:{zone.ZoneId}:n={n}:V={zone.VolumeM3}");
                    else
                    {
                        qv=n*zone.VolumeM3/3600d;
                        local.Add($"Stage-D mechanical preset airflow is materialized from AT Indoor Conditions/use: n={(atUse.RltAirChangePerHour.HasValue?"RLT":"HYGIENIC")}={n:0.###} 1/h × V={zone.VolumeM3:0.###} m³. Systems owns delivery, not the requirement.");
                    }
                    if(string.Equals(ventilationPreset,"MECHANICAL_AIR_RENEWAL",StringComparison.Ordinal))
                    {
                        var hr=atUse.Group==UsageProfileGroup.Residential
                            ? B8110PublicVentilationCatalog.ResolveHeatRecovery(atUse.Group,"COUNTERFLOW_NO_MOISTURE","2018_PLUS")
                            : B8110PublicVentilationCatalog.ResolveHeatRecovery(atUse.Group,"PLATE_NO_MOISTURE","2018_PLUS");
                        eta=hr.TemperatureEfficiency;
                        local.Add($"Heat-recovery preset resolved by AT use group: {hr.TypeId}; etaT={hr.TemperatureEfficiency:0.###}; {hr.SourceReference}.");
                    }
                    summerBypass=true;
                }
                else if(useContext?.OperatingProfile?.VentilationRequirementReference is { } siaRequirement)
                {
                    var lpsPerM2=siaRequirement.KnownComponentTotalLpsM2;
                    if(!double.IsFinite(lpsPerM2) || lpsPerM2<=0d || !(zone.FloorAreaM2>0d))
                        diagnostics.Add($"ERROR:STAGED_VENTILATION_REQUIREMENT_INVALID:{zone.ZoneId}:SIA_LPS_M2={lpsPerM2}:A={zone.FloorAreaM2}");
                    else
                    {
                        qv=lpsPerM2*zone.FloorAreaM2/1000d;
                        local.Add($"Stage-D mechanical preset airflow is materialized from the hourly Operating Profile ventilation requirement: qv={lpsPerM2:0.###} l/(s·m²) × A={zone.FloorAreaM2:0.###} m² = {qv.Value:0.#####} m³/s; basis={siaRequirement.Basis}.");
                    }
                    // A SIA operating profile does not determine the Austrian residential/non-residential HR
                    // equipment row. Preserve mechanical delivery and schedule ownership but do not invent etaT.
                    if(string.Equals(ventilationPreset,"MECHANICAL_AIR_RENEWAL",StringComparison.Ordinal))
                        local.Add("MECHANICAL_AIR_RENEWAL is installed, but no AT/B8110 use-group profile exists to select an H5057/B8110 heat-recovery default. Hourly M2 therefore keeps etaT unresolved unless a custom typed ventilation/RLT system supplies it.");
                    summerBypass=eta is >0d;
                }
                else
                {
                    mechanical=false;
                    local.Add("NONAT_VENTILATION_UNRESOLVED_ZERO: The hourly non-AT Operating Profile provides neither an actual airflow owner nor a numerical ventilation-requirement reference. No mechanical airflow is invented; the M2 balance continues with zero explicit ventilation airflow (other independently owned infiltration/airflow terms remain unchanged). Provide a custom Ventilation/RLT design flow to model mechanical ventilation.");
                }
            }
            else
            {
                if(useContext?.Profile is null && useContext?.OperatingProfile is not null && useContext.OperatingProfile.VentilationRequirementReference is null && useContext.OperatingProfile.MinimumVentilationRateLpsM2 is null)
                    local.Add("NONAT_VENTILATION_UNRESOLVED_ZERO: The hourly non-AT Operating Profile provides no numerical ventilation requirement. Natural/system ventilation is therefore not invented; the explicit ventilation contribution is zero until an airflow owner is supplied.");
                if(string.Equals(ventilationPreset,"NATURAL",StringComparison.Ordinal) && useContext?.OperatingProfile?.VentilationRequirementReference is { } naturalRequirement && naturalRequirement.KnownComponentTotalLpsM2>0d)
                {
                    local.Add($"NATURAL_REQUIREMENT_AIRFLOW_OWNER:{naturalRequirement.KnownComponentTotalLpsM2:0.######}: The explicit NATURAL system preset owns conversion of the use-profile outdoor-air requirement to actual zone airflow. Runtime modulation remains use-profile/occupancy controlled; no fan or heat-recovery ownership is implied.");
                }
                local.Add(ventilationPreset=="NATURAL"
                    ? "Natural-ventilation preset: no mechanical technical-system airflow is authored; a numerical Indoor Conditions requirement may become actual airflow only through this explicit NATURAL owner."
                    : "No mechanical ventilation subsystem is installed. Systems does not create an EN 16798 requirement fallback; ventilation requirements remain owned by Indoor Conditions.");
            }

            if(terminalFlow?.TryGetValue(zone.ZoneId,out var assignedFlow)==true)
            {
                if(!mechanical||qv is not >0d||!double.IsFinite(assignedFlow)||assignedFlow<=0)throw new InvalidOperationException("REF14C4 mechanical airflow owner unresolved: "+zone.ZoneId);
                if(sharedFlows.TryGetValue(zone.ZoneId,out var branchFlow)&&Math.Abs(assignedFlow-branchFlow)>1e-10)
                    throw new InvalidOperationException("Competing hourly and monthly terminal airflow for "+zone.ZoneId);
                qv=assignedFlow;
                local.Add("REF14C4 connected terminal design airflow allocation: "+assignedFlow.ToString("R")+" m3/s; common design total retained.");
            }
            if(eta is <0d or >1d)
            {
                diagnostics.Add($"ERROR:HEAT_RECOVERY_EFFICIENCY_RANGE:{zone.ZoneId}:{eta}");
                eta=null;
            }
            var supplyControl=mechanical && eta is >0d ? EawVentilationSupplyControlMode.HeatRecovery : EawVentilationSupplyControlMode.OutdoorAir;
            var hrControl=supplyControl==EawVentilationSupplyControlMode.HeatRecovery
                ? summerBypass ? EawHeatRecoveryControlMode.AutoBypass : EawHeatRecoveryControlMode.Always
                : EawHeatRecoveryControlMode.Off;
            if(supplyControl==EawVentilationSupplyControlMode.HeatRecovery)
                local.Add($"EAW system adapter resolves installed sensible heat recovery to {hrControl}; AUTO_BYPASS uses the explicit hourly EAW free-cooling controller, not an ISO default.");

            // Stage H1 temporary runtime bridge: an installed design airflow is no longer interpreted as a 24/7
            // actual airflow. It is modulated by the zone (or explicit RLT) operating profile. The minimum occupied
            // fraction is anchored to the authored/national hygienic air-change requirement where available.
            var ventilationOperatingProfileId=string.IsNullOrWhiteSpace(rlt?.OperatingProfileId)?null:rlt!.OperatingProfileId!.Trim();
            var hasUseRuntime=useContext?.OperatingProfile?.VentilationRuntimeProfile is not null;
            var runtimeControl=mechanical
                ? ventilationOperatingProfileId is null && hasUseRuntime
                    ? EawVentilationRuntimeControlMode.UseProfileSchedule
                    : EawVentilationRuntimeControlMode.OccupancyWithMinimum
                : EawVentilationRuntimeControlMode.OccupancySchedule;
            var hygienicAch=ventilation?.HygienicAirChangeRatePerHour ?? useContext?.Profile?.HygienicAirChangePerHour;
            if(hygienicAch is null && qv is >0d && zone.VolumeM3>0d && useContext?.OperatingProfile?.VentilationRequirementReference is not null)
                hygienicAch=qv.Value*3600d/zone.VolumeM3;
            var minimumOccupiedFraction=0d;
            if(mechanical && qv is >0d && hygienicAch is >0d && double.IsFinite(hygienicAch.Value) && zone.VolumeM3>0d)
            {
                var hygienicFlow=hygienicAch.Value*zone.VolumeM3/3600d;
                minimumOccupiedFraction=Math.Clamp(hygienicFlow/qv.Value,0d,1d);
            }
            if(mechanical)
                local.Add(runtimeControl==EawVentilationRuntimeControlMode.UseProfileSchedule
                    ? $"Hourly mechanical ventilation runtime uses the resolved use-profile ventilation schedule: controller={runtimeControl}; design airflow remains system-owned; schedule=ZONE_USE_PROFILE; provenance={useContext?.OperatingProfile?.VentilationRuntimeProfile?.Provenance.StandardId??"UNRESOLVED"}."
                    : $"Hourly mechanical ventilation runtime is occupancy-scheduled: controller={runtimeControl}; minimum-occupied-flow={minimumOccupiedFraction:0.###} of design; unoccupied-flow=0; schedule={(ventilationOperatingProfileId??"ZONE_OPERATING_PROFILE")}.");
            if(ventilationOperatingProfileId is not null)
                local.Add($"Custom RLT operating profile '{ventilationOperatingProfileId}' overrides the zone operating profile for ventilation runtime only.");

            var nightAvailable=ventilation?.NightVentilationAvailable ?? false;
            double? nightFlow=null;
            double? nightHours=null;
            var nightControl=EawNightVentilationControlMode.Off;
            var physicalNight=systems.PhysicalProfileSources?.Air?.Any(a=>a.NightPath is not null&&a.Zones.Count==1&&a.Zones[0].ZoneId==zone.ZoneId&&a.Zones[0].NightControl is not null)==true;
            if(nightAvailable&&physicalNight)local.Add("Night ventilation is owned by the physical AHU path; legacy free-cooling controller is not executed.");
            if(nightAvailable&&!physicalNight)
            {
                var profileNightAch=useContext?.Profile?.NightAirChangePerHour ?? 0d;
                var baseNightAch=hygienicAch is >0d ? hygienicAch.Value : 0d;
                var nightAch=Math.Max(baseNightAch,profileNightAch);
                if(nightAch>0d && zone.VolumeM3>0d)
                {
                    nightFlow=nightAch*zone.VolumeM3/3600d;
                    if(mechanical && qv is >0d) nightFlow=Math.Min(nightFlow.Value,qv.Value);
                    nightHours=Math.Min(8d,useContext?.Profile?.DailyNightVentilationHours ?? 8d);
                    if(nightFlow is >0d && nightHours is >0d)
                    {
                        nightControl=EawNightVentilationControlMode.FreeCooling;
                        local.Add($"Night ventilation is executable by the temporary EAW free-cooling controller: qv={nightFlow.Value:0.#####} m³/s; duration={nightHours.Value:0.###} h/day allocated to the overnight window ending 06:00; thermal guards prevent winter overcooling.");
                    }
                }
                if(nightControl==EawNightVentilationControlMode.Off)
                    local.Add("Night ventilation was authored as available but no positive source-backed hygienic/night airflow could be resolved; hourly night control remains OFF rather than inventing a flow.");
            }

            var lightingPower=ResolveLightingPower(lightingDefinitions,zone.ZoneId,local);
            var heatingCapacity=heating is null?null:AllocatedPowerWatts(ResolveHeatingRatedPowerKilowatts(heating),heating.ZoneIds.Select(z=>z.Value),zone.ZoneId,zoneMap);
            var coolingCapacity=cooling is null?null:AllocatedPowerWatts(cooling.Generator.RatedCapacityKilowatts,cooling.ZoneIds.Select(z=>z.Value),zone.ZoneId,zoneMap);
            // Installed ownership is defined by the typed subsystem that actually materialized for this zone,
            // not by the mere presence of a raw Stage-D preset selector. Some presets are intentionally
            // non-applicable to a use group (for example H 5058 non-residential cooling for residential
            // profiles); treating that selector as installed created false EAW-GH-SYS-432 diagnostics.
            var nonAtHourlyUse=useContext?.Profile is null && useContext?.OperatingProfile is not null;
            var heatingPresetInstalled=nonAtHourlyUse && heatingSelection?.Mode==EawSubsystemAuthoringMode.PresetReference && !string.IsNullOrWhiteSpace(heatingPreset);
            var coolingPresetInstalled=nonAtHourlyUse && coolingSelection?.Mode==EawSubsystemAuthoringMode.PresetReference && !string.IsNullOrWhiteSpace(coolingPreset);
            var heatingInstalled=heating is not null || heatingPresetInstalled;
            var coolingInstalled=cooling is not null || coolingPresetInstalled;
            if(heatingPreset is not null && heating is null)
                local.Add(heatingPresetInstalled
                    ? $"Stage-D heating preset reference '{heatingPreset}' is retained as country-neutral hourly installed-service ownership; AT H5056 typed materialization is not applicable to this non-AT operating profile."
                    : $"Stage-D heating preset reference '{heatingPreset}' did not materialize a typed heating owner for this AT use and is therefore not treated as installed.");
            if(coolingPreset is not null && cooling is null)
                local.Add(coolingPresetInstalled
                    ? $"Stage-D cooling preset reference '{coolingPreset}' is retained as country-neutral hourly installed-service ownership; AT H5058 typed materialization is not applicable to this non-AT operating profile."
                    : $"Stage-D cooling preset reference '{coolingPreset}' did not materialize a typed cooling owner for this AT use and is therefore not treated as installed.");
            // One hourly capacity rule: 0 W when not installed, source-rated when
            // specified, and a non-binding numerical ceiling otherwise.
            var capacityMode=EawHvacCapacityMode.InstalledCapacity;
            heatingCapacity=EawHvacCapacityLimits.Resolve(heatingInstalled,heatingCapacity,zone.ZoneId,"Heating");
            coolingCapacity=EawHvacCapacityLimits.Resolve(coolingInstalled,coolingCapacity,zone.ZoneId,"Cooling");
            local.Add($"Hourly H/C availability and zone-side ceiling: PH={heatingCapacity:0.###} W, PC={coolingCapacity:0.###} W; unspecified installed rating uses {EawHvacCapacityLimits.UnspecifiedInstalledWatts:0} W as a numerical ceiling only.");

            var (heatingPerformanceKind,heatingPerformance)=ResolveHeatingPerformance(heating);
            var heatingCarrier=heating?.Generator.EnergyCarrier.ToString().ToUpperInvariant() ?? SystemPresetCatalog.HeatingCarrier(heatingPreset);
            var (coolingPerformanceKind,coolingPerformance)=ResolveCoolingPerformance(cooling);
            var coolingCarrier=cooling?.Generator.FinalEnergyCarrier.ToString().ToUpperInvariant() ?? SystemPresetCatalog.CoolingCarrier(coolingPreset);

            owners[zone.ZoneId]=new EawHourlyZoneSystemOwnership(
                zone.ZoneId,
                heatingInstalled,
                coolingInstalled,
                lightingDefinitions is { Count: >0 },
                mechanical,
                qv,
                eta,
                summerBypass,
                zoneSelection is not null ? "EAW_STAGE_G_ZONE_SERVICE_OWNERSHIP" : systems.TechnicalSystemSelections is null ? "EAW_BUILDING_SYSTEMS_STABLE_ZONE_OWNERSHIP" : "EAW_STAGE_D_CANONICAL_SYSTEMS_STABLE_ZONE_OWNERSHIP",
                local,
                lightingPower,
                capacityMode,
                heatingCapacity,
                coolingCapacity,
                heatingPerformanceKind,
                heatingPerformance,
                heatingCarrier,
                coolingPerformanceKind,
                coolingPerformance,
                coolingCarrier,
                supplyControl,
                hrControl,
                null,
                runtimeControl,
                minimumOccupiedFraction,
                0d,
                ventilationOperatingProfileId,
                nightAvailable,
                nightFlow,
                nightHours,
                nightControl)
            {
                LightingDimmingAvailable=lightingDefinitions is {Count:1}?lightingDefinitions[0].DimmingAvailable:null,
                LightingDaylightDeskModel=lightingDefinitions is {Count:1}?lightingDefinitions[0].DaylightDeskModel:null,
                LightingRatedArtificialIlluminanceLux=lightingDefinitions is {Count:1}?lightingDefinitions[0].RatedArtificialIlluminanceLux:null,
                LightingDimmingCurve=lightingDefinitions is {Count:1}?lightingDefinitions[0].DimmingCurve:null,
                LightingSwitchingGroups=lightingDefinitions is {Count:1}?lightingDefinitions[0].SwitchingGroups:null
            };
        }

        foreach(var z in heatingByZone.Keys.Concat(coolingByZone.Keys).Concat(lightingByZone.Keys).Concat(ventByZone.Keys).Concat(rltByZone.Keys).Distinct(StringComparer.Ordinal).Where(z=>!zoneMap.ContainsKey(z)))
            diagnostics.Add($"ERROR:SYSTEM_REFERENCES_UNKNOWN_ZONE:{z}");

        return new EawHourlySystemOwnershipSet(owners,diagnostics);
    }

    private static double? AllocateAirflowByVolume(double totalCubicMetresPerHour,IEnumerable<string> servedZoneIds,ZoneRecord zone,IReadOnlyDictionary<string,ZoneRecord> zoneMap,List<string> diagnostics,string source)
    {
        var served=servedZoneIds.Distinct(StringComparer.Ordinal).Where(zoneMap.ContainsKey).ToArray();
        var totalVolume=served.Sum(id=>Math.Max(0d,zoneMap[id].VolumeM3));
        if(totalVolume<=1e-9)
        {
            diagnostics.Add($"ERROR:MECHANICAL_AIRFLOW_ALLOCATION_VOLUME_INVALID:{zone.ZoneId}:{source}");
            return null;
        }
        return totalCubicMetresPerHour*Math.Max(0d,zone.VolumeM3)/totalVolume/3600d;
    }

    private static Dictionary<string,List<T>> IndexByZone<T>(IEnumerable<T> items,Func<T,IEnumerable<string>> zones,string label,List<string> diagnostics,bool allowMultiple=false)
    {
        var result=new Dictionary<string,List<T>>(StringComparer.Ordinal);
        foreach(var item in items)
        foreach(var zoneId in zones(item).Distinct(StringComparer.Ordinal))
        {
            if(!result.TryGetValue(zoneId,out var list)) result[zoneId]=list=new List<T>();
            list.Add(item);
            if(!allowMultiple && list.Count>1) diagnostics.Add($"ERROR:{label}_OWNER_OVERLAP:{zoneId}:{list.Count}");
        }
        return result;
    }

    private static T? SingleOwner<T>(IReadOnlyDictionary<string,List<T>> map,string zoneId,string label,List<string> diagnostics) where T:class
    {
        if(!map.TryGetValue(zoneId,out var list)||list.Count==0) return null;
        if(list.Count>1)
        {
            if(!diagnostics.Any(x=>x.StartsWith($"ERROR:{label}_OWNER_OVERLAP:{zoneId}:",StringComparison.Ordinal)))
                diagnostics.Add($"ERROR:{label}_OWNER_OVERLAP:{zoneId}:{list.Count}");
            return list[0];
        }
        return list[0];
    }

    private static double? ResolveLightingPower(IReadOnlyList<EawLightingSystemDefinition>? definitions,string zoneId,List<string> local)
    {
        if(definitions is null||definitions.Count==0) return null;
        var rows=definitions.Select(x=>x.H5059).ToArray();
        var fraction=rows.Sum(x=>x.AreaFraction);
        if(rows.Any(x=>x.SpecificConnectedLightingPowerWattsPerSquareMetre is not >0d)||fraction<0.999||fraction>1.001)
        {
            local.Add($"H 5059 lighting ownership for {zoneId} does not provide a complete 100% area-weighted connected-power definition; hourly connected lighting power remains unresolved rather than inferred from BelEB.");
            return null;
        }
        var power=rows.Sum(x=>x.AreaFraction*x.SpecificConnectedLightingPowerWattsPerSquareMetre!.Value);
        local.Add($"H 5059 connected lighting power resolved by area share: {power:0.###} W/m².");
        return power;
    }

    private static double? ResolveHeatingRatedPowerKilowatts(EawHeatingSystemData heating) =>
        CanonicalEquipment.GeneratorRating(heating.Generator);

    private static double? AllocatedPowerWatts(double? totalKilowatts,IEnumerable<string> servedZoneIds,string zoneId,IReadOnlyDictionary<string,ZoneRecord> zoneMap)
    {
        if(totalKilowatts is not >0d||!double.IsFinite(totalKilowatts.Value)) return null;
        var served=servedZoneIds.Distinct(StringComparer.Ordinal).Where(zoneMap.ContainsKey).ToArray();
        var totalArea=served.Sum(id=>Math.Max(0d,zoneMap[id].FloorAreaM2));
        if(totalArea<=1e-9||!zoneMap.TryGetValue(zoneId,out var zone)) return null;
        return totalKilowatts.Value*1000d*Math.Max(0d,zone.FloorAreaM2)/totalArea;
    }

    private static (EawSystemPerformanceKind Kind,double? Value) ResolveHeatingPerformance(EawHeatingSystemData? heating)
    {
        if(heating is null) return (EawSystemPerformanceKind.None,null);
        var o=heating.Generator.Overrides;
        if(o.HeatPumpTestCop is >0d) return (EawSystemPerformanceKind.Cop,o.HeatPumpTestCop);
        if(o.GeneratorEfficiencyAtFullLoad is >0d) return (EawSystemPerformanceKind.Efficiency,o.GeneratorEfficiencyAtFullLoad);
        return (EawSystemPerformanceKind.None,null);
    }

    private static (EawSystemPerformanceKind Kind,double? Value) ResolveCoolingPerformance(EawCoolingSystemData? cooling)
    {
        if(cooling?.Generator.DeclaredEerOrCop is not >0d) return (EawSystemPerformanceKind.None,null);
        return cooling.Generator.SystemKind==H5058CoolingSystemKind.AbsorptionActivatedSlab
            ? (EawSystemPerformanceKind.DeclaredRatio,cooling.Generator.DeclaredEerOrCop)
            : (EawSystemPerformanceKind.Eer,cooling.Generator.DeclaredEerOrCop);
    }
}


/// <summary>
/// WP-23 R7G R3 canonical single-zone-emitter capacity mapping. Zone Manager
/// service availability overrides stale typed service assignments, and each
/// installed service uses its one declared emitter limit or the numerical default.
/// Draft generator, hydraulic, storage and emitter controllers remain excluded.
/// </summary>
public static class EawActualHvacCapacityBridge
{
    public static EawHourlySystemOwnershipSet Apply(
        EawHourlySystemOwnershipSet accepted,
        EawZoneAssignmentPlan plan,
        BuildingModelSnapshot building)
    {
        ArgumentNullException.ThrowIfNull(accepted);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(building);
        // Legacy R7GActualHourlyRequested is read for file compatibility but is not a mode switch.
        var expected=building.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
        if(plan.ZoneHvacLimits.Count!=expected.Count ||
            plan.ZoneHvacLimits.Keys.Any(id=>!expected.Contains(id)))
            throw new InvalidOperationException("EAW-R7G-LIMIT-COVERAGE: every stable ZoneId must have exactly one frozen capacity policy.");
        if(!accepted.Covers(expected))
            throw new InvalidOperationException("EAW-R7G-OWNER-HOLD: accepted system owner is incomplete; capacity limits cannot repair source ownership.");
        var owners=new Dictionary<string,EawHourlyZoneSystemOwnership>(StringComparer.Ordinal);
        var diagnostics=new List<string>(accepted.Diagnostics);
        foreach(var zone in building.Zones.OrderBy(x=>x.ZoneId,StringComparer.Ordinal))
        {
            var id=zone.ZoneId;
            var owner=accepted.ByZoneId[id];
            var limits=plan.ZoneHvacLimits[id];
            if(!string.Equals(limits.ZoneId,id,StringComparison.Ordinal))
                throw new InvalidOperationException("EAW-R7G-ZONE-MISMATCH: policy key and ZoneId disagree: "+id);
            static double? Validate(string zoneId,string service,double? value)
            {
                if(value is { } watts && (!double.IsFinite(watts)||watts<0d||watts>1e9))
                    throw new InvalidOperationException($"EAW-R7G-CAPACITY-INVALID: {zoneId} {service}={watts} W; zero watts is allowed as a zone-side emitter boundary condition.");
                return value;
            }
            // A resolved Zone Manager service is the authoritative source of
            // installation, not a second accepted typed-owner selector.
            var heatingInstalled=limits.HeatingInstalled ??
                (limits.HeatingCapSource.StartsWith("NOT_INSTALLED",StringComparison.Ordinal)?false:owner.HeatingSystemInstalled);
            var coolingInstalled=limits.CoolingInstalled ??
                (limits.CoolingCapSource.StartsWith("NOT_INSTALLED",StringComparison.Ordinal)?false:owner.CoolingSystemInstalled);
            var authoredHeating=Validate(id,"Heating",limits.HeatingEmitterCapWatts);
            var authoredCooling=Validate(id,"Cooling",limits.CoolingEmitterCapWatts);
            // Only ONE Zone Manager emitter rated-power field per service owns the
            // ISO 52016 thermal ceiling. Accepted generator nameplate is not a
            // second additive or implicit min-cap in this zone-side model.
            var heating=EawHvacCapacityLimits.Resolve(heatingInstalled,authoredHeating,id,"Heating");
            var cooling=EawHvacCapacityLimits.Resolve(coolingInstalled,authoredCooling,id,"Cooling");
            var origin=$"R7G_UNIFIED_ZONE_CAPACITY;PH={heating:R}W;PC={cooling:R}W;H_INSTALLED={heatingInstalled};C_INSTALLED={coolingInstalled};H_SRC={limits.HeatingCapSource};C_SRC={limits.CoolingCapSource}";
            diagnostics.Add("R7G_ACTUAL_HVAC_ZONE:"+id+":"+origin);
            owners[id]=owner with
            {
                CapacityMode=EawHvacCapacityMode.InstalledCapacity,
                HeatingSystemInstalled=heatingInstalled,
                CoolingSystemInstalled=coolingInstalled,
                MaximumHeatingPowerWatts=heating,
                MaximumCoolingPowerWatts=cooling,
                Source=owner.Source+"|R7G_UNIFIED_ZONE_CAPACITY",
                Diagnostics=owner.Diagnostics.Concat(new[]{origin}).ToArray(),
            };
        }
        diagnostics.Add("R7G_UNIFIED_HVAC: HOURLY_EPW one zone-side emitter rating per installed service; no rating = 1000000 W numerical ceiling, Not installed = 0 W; no research generator, storage, curve, hydraulic or controller execution.");
        return new EawHourlySystemOwnershipSet(owners,diagnostics);
    }
}
