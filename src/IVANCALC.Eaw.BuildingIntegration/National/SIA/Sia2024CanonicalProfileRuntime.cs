using System.Text.Json;
using System.Text.Json.Nodes;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Project/provider overrides used by the canonical profile editor for SIA source-code fields that are
/// not owned by the common EAW UsageProfileOverrides contract. Keys are stable dotted JSON paths.
/// </summary>
public sealed class Sia2024CanonicalOverrides
{
    public Dictionary<string,double> Scalars { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string,double[]> Vectors { get; set; } = new(StringComparer.Ordinal);
    public bool HasAny => Scalars.Count>0 || Vectors.Count>0;
    public Sia2024CanonicalOverrides Clone() => new()
    {
        Scalars = Scalars.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal),
        Vectors = Vectors.ToDictionary(x=>x.Key,x=>x.Value.ToArray(),StringComparer.Ordinal)
    };
}

public sealed record Sia2024CanonicalField(
    string Section,string Path,string Label,double? Value,string? TextValue,string Unit,
    string Origin,string Role,bool Editable,string? Note=null);

public sealed record Sia2024CanonicalSchedule(
    string Section,string Path,string Label,IReadOnlyList<double> Values,
    string Origin,string Role,bool Editable,string? Note=null);

public sealed record Sia2024CanonicalProfileView(
    JsonObject Resolved,
    IReadOnlyList<Sia2024CanonicalField> Fields,
    IReadOnlyList<Sia2024CanonicalSchedule> Schedules);

/// <summary>
/// Source-compatible dependency resolver/inspector for the user-supplied SIA2024 Python profile generator.
/// It starts from the frozen per-scenario input snapshot embedded in V4, applies project overrides and then
/// recalculates the scalar/24 h dependencies that are visible in the canonical profile editor. Envelope and
/// technical-system reference values remain REFERENCE data and never overwrite actual EAW ownership.
/// </summary>
public static class Sia2024CanonicalProfileRuntime
{
    private static readonly HashSet<string> DerivedAnnualEnergyPaths=new(StringComparer.Ordinal)
    {
        "equipment.equipment_annual_energy","equipment.process_annual_energy","equipment.equipment_process_annual_energy",
        "lighting.lighting_annual_energy","ventilation.ventilation_annual_power","water.annual_dhw_energy_kwh_m2_year",
        "water.annual_dhw_volume_l_m2_year","water.annual_water_volume_l_m2_year"
    };

    // These values are outputs of the canonical SIA dependency graph even when the frozen Python
    // input snapshot happened to persist an already-resolved number. Keeping them DERIVED prevents
    // mutually-dependent inputs (for example m²/person and person/m²) from becoming editable twice.
    private static readonly HashSet<string> DerivedPaths=new(StringComparer.Ordinal)
    {
        "dimensions.external_walls_length","dimensions.external_walls_depth","dimensions.net_floor_area",
        "dimensions.thermal_envelope_area","dimensions.window_to_gross_facade_ratio","dimensions.glass_area",
        "dimensions.window_area","dimensions.opaque_area","dimensions.glass_to_floor_ratio",
        "calendar.non_usage_days_per_year","calendar.usage_days_per_year","calendar.simultaneous_factor",
        "climate.air_velocity.cooling_case","climate.air_velocity.heating_case",
        "people.occupancy_density","people.co2_emission","people.total_heat_emission",
        "people.sensible_heat_emission.cooling_case","people.sensible_heat_emission.heating_case",
        "people.specific_sensible_heat_emission","people.moisture_production_person.cooling_case",
        "people.moisture_production_person.heating_case","people.schedule_occupancy_heat","people.schedule_occupancy_sensible_heat_emission",
        "people.occupancy_usage_hours","people.occupancy_full_load_hours",
        "equipment.heat_gain_equipment","equipment.schedule_equipment_power","equipment.schedule_equipment_heat",
        "equipment.equipment_steady_state_load","equipment.equipment_day_full_load_hours",
        "equipment.equipment_off_day_full_load_hours","equipment.equipment_daily_energy",
        "equipment.equipment_annual_hours","equipment.equipment_annual_energy","equipment.process_annual_energy",
        "equipment.equipment_process_annual_energy",
        "lighting.reference_illuminance","lighting.room_index","lighting.room_efficiency_factor",
        "lighting.usage_hours_day","lighting.usage_hours_night","lighting.usage_hours_total",
        "lighting.usage_hours_total_profile","lighting.power_lighting","lighting.schedule_lighting",
        "lighting.lighting_annual_hours","lighting.lighting_annual_energy",
        "daylight.correction_factor_presence_control","daylight.k_t_light","daylight.k_li_light",
        "daylight.k_b_light","daylight.glass_ratio_max_daylight","daylight.t_light_min",
        "daylight.t_light_11","daylight.t_light_present",
        "ventilation.max_co2_concentration","ventilation.hygiene_related_outdoor_air_flow",
        "ventilation.ventilation_rate_person","ventilation.ventilation_rate_building",
        "ventilation.ventilation_rate_total","ventilation.schedule_ventilation",
        "ventilation.schedule_ventilation_air","ventilation.schedule_ventilation_power",
        "ventilation.ventilation_control_type","ventilation.ventilation_full_load_hours",
        "ventilation.ventilation_annual_hours","ventilation.ventilation_electricity_annual_hours",
        "ventilation.ventilation_power","ventilation.ventilation_annual_power",
        "water.dhw_demand_per_person_l_d","water.water_demand_per_person_l_d",
        "water.annual_dhw_volume_l_m2_year","water.annual_water_volume_l_m2_year",
        "water.annual_dhw_energy_kwh_m2_year"
    };

    private static readonly Dictionary<string,string> LabelOverrides=new(StringComparer.Ordinal)
    {
        ["dimensions.room_length"]="Reference room length", ["dimensions.room_depth"]="Reference room depth", ["dimensions.room_height"]="Reference room height",
        ["dimensions.net_floor_area"]="Reference net floor area", ["dimensions.external_walls"]="External wall count", ["dimensions.external_walls_length"]="External walls along room length", ["dimensions.external_walls_depth"]="External walls along room depth",
        ["dimensions.gross_to_net_factor"]="Gross-to-net façade factor", ["dimensions.thermal_envelope_area"]="Reference thermal-envelope area", ["dimensions.glass_percentage"]="Glazing percentage", ["dimensions.glass_area"]="Reference glass area",
        ["dimensions.reduction_factor_window_frame"]="Glazing/frame area factor", ["dimensions.window_to_gross_facade_ratio"]="Window-to-gross-façade ratio", ["dimensions.window_area"]="Reference window area", ["dimensions.opaque_area"]="Reference opaque façade area", ["dimensions.glass_to_floor_ratio"]="Glass-to-floor-area ratio",
        ["building_physics.type"]="Reference scenario class", ["building_physics.u_value_window"]="Reference window U-value", ["building_physics.u_value_opaque_components"]="Reference opaque-component U-value", ["building_physics.g_value_glazing"]="Reference glazing g-value", ["building_physics.g_value_total"]="Reference total solar-energy transmittance gₜₒₜ",
        ["building_physics.light_transmission_factor"]="Reference visible-light transmittance", ["building_physics.reduction_factor_solar_gains"]="Solar-gain reduction factor", ["building_physics.shading_activation_threshold"]="Solar-protection activation threshold", ["building_physics.heat_storage_capacity"]="Reference effective heat-storage capacity", ["building_physics.thermal_bridge_surcharge"]="Reference thermal-bridge surcharge",
        ["climate.design_temperature.cooling_case"]="Cooling design temperature", ["climate.design_temperature.heating_case"]="Heating design temperature",
        ["climate.average_temperature.cooling_case"]="Cooling-case mean indoor temperature", ["climate.average_temperature.heating_case"]="Heating-case mean indoor temperature",
        ["climate.relative_humidity.cooling_case"]="Cooling-case relative humidity", ["climate.relative_humidity.heating_case"]="Heating-case relative humidity",
        ["climate.air_velocity.cooling_case"]="Cooling-case indoor air velocity", ["climate.air_velocity.heating_case"]="Heating-case indoor air velocity",
        ["people.area_per_person"]="Area per person", ["people.occupancy_density"]="Occupancy density", ["people.activity_level"]="Activity level", ["people.co2_emission"]="CO₂ generation per person", ["people.total_heat_emission"]="Total heat emission per person",
        ["people.clothing.cooling_case"]="Cooling-case clothing insulation", ["people.clothing.heating_case"]="Heating-case clothing insulation",
        ["people.sensible_heat_emission.cooling_case"]="Sensible heat emission per person · cooling", ["people.sensible_heat_emission.heating_case"]="Sensible heat emission per person · heating",
        ["people.moisture_production_person.cooling_case"]="Moisture production per person · cooling", ["people.moisture_production_person.heating_case"]="Moisture production per person · heating",
        ["people.schedule_occupancy_heat"]="Occupancy sensible-heat schedule (source auxiliary)",
        ["people.specific_sensible_heat_emission"]="Specific sensible people gain", ["people.moisture_production_non_person"]="Non-person moisture production", ["people.schedule_occupancy"]="Occupancy schedule", ["people.schedule_occupancy_sensible_heat_emission"]="Sensible people-gain schedule", ["people.occupancy_usage_hours"]="Occupied hours per day", ["people.occupancy_full_load_hours"]="Occupancy full-load hours per day",
        ["calendar.days_off_per_week"]="Non-operational days per week", ["calendar.non_usage_days_per_year"]="Non-operational days per year", ["calendar.usage_days_per_year"]="Operating days per year", ["calendar.monthly_simultaneous_profile"]="Monthly simultaneity profile", ["calendar.simultaneous_factor"]="Annual simultaneity factor",
        ["equipment.electrical_power_equipment"]="Equipment electrical power density", ["equipment.process_systems_power"]="Process electrical power density", ["equipment.heat_gain_equipment"]="Equipment sensible heat gain", ["equipment.schedule_equipment"]="Equipment use schedule", ["equipment.schedule_equipment_power"]="Equipment + process power schedule", ["equipment.schedule_equipment_heat"]="Equipment heat-gain schedule", ["equipment.equipment_steady_state_load"]="Off-period equipment load fraction",
        ["equipment.equipment_day_full_load_hours"]="Equipment full-load hours · operating day", ["equipment.equipment_off_day_full_load_hours"]="Equipment full-load hours · non-operating day", ["equipment.equipment_daily_energy"]="Equipment daily energy", ["equipment.equipment_annual_hours"]="Equivalent annual equipment hours", ["equipment.equipment_annual_energy"]="Annual equipment electricity", ["equipment.process_annual_energy"]="Annual process electricity", ["equipment.equipment_process_annual_energy"]="Annual equipment + process electricity",
        ["lighting.illuminance"]="Maintained illuminance", ["lighting.correction_factor_k0"]="Illuminance correction factor k₀", ["lighting.lamp_luminous_efficacy"]="Reference lamp luminous efficacy", ["lighting.reference_illuminance"]="Corrected reference illuminance", ["lighting.evaluation_plane"]="Work-plane height", ["lighting.room_index"]="Room index", ["lighting.room_efficiency_factor"]="Room utilisation factor", ["lighting.maintenance_factor"]="Lighting maintenance factor", ["lighting.is_residential"]="Residential lighting profile", ["lighting.is_server_or_cooling"]="Server/cooling-room lighting profile",
        ["lighting.usage_hours_day"]="Lighting availability · daytime", ["lighting.usage_hours_night"]="Lighting availability · nighttime", ["lighting.usage_hours_total"]="Total lighting availability per day", ["lighting.usage_hours_total_profile"]="Lighting availability schedule", ["lighting.power_lighting"]="Reference lighting power density", ["lighting.schedule_lighting"]="Calculated lighting schedule", ["lighting.schedule_lighting_power"]="Reference lighting-power schedule", ["lighting.lighting_annual_hours"]="Equivalent annual lighting hours", ["lighting.lighting_annual_energy"]="Annual reference lighting electricity",
        ["daylight.presence_type"]="Presence-control type", ["daylight.correction_factor_presence_control"]="Presence-control correction factor", ["daylight.simultaneity_factor"]="Lighting simultaneity factor", ["daylight.k_t_light"]="Visible-transmittance correction factor kₜ", ["daylight.h_st_light"]="Window-lintel offset", ["daylight.k_li_light"]="Window-lintel correction factor kLi", ["daylight.a_b_light"]="Balcony projection depth", ["daylight.k_b_light"]="Balcony correction factor kB", ["daylight.k_sur_light"]="Horizon-shading correction factor kSur", ["daylight.k_c_light"]="Daylight correction factor kC", ["daylight.k_re_light"]="Room/exposure correction factor kRe", ["daylight.k_sp1_light"]="Daylight correction factor kSp1", ["daylight.k_sp2_light"]="Daylight correction factor kSp2",
        ["daylight.glass_ratio_max_daylight"]="Glass-to-floor ratio for maximum daylight benefit", ["daylight.t_light_min"]="Minimum lighting full-load hours", ["daylight.t_light_11"]="Lighting full-load hours for an 11 h day", ["daylight.t_light_present"]="Lighting full-load hours incl. presence control",
        ["ventilation.indoor_air_quality_category"]="Indoor-air-quality category (IDA)", ["ventilation.emission_category"]="Building-emission category (LPB)", ["ventilation.max_co2_concentration"]="Maximum indoor CO₂ above outdoor", ["ventilation.ventilation_rate_person"]="Person-related outdoor-air rate", ["ventilation.ventilation_rate_non_person"]="Explicit non-person outdoor-air rate", ["ventilation.ventilation_rate_building"]="Building-emission outdoor-air rate", ["ventilation.ventilation_rate_total"]="Total design outdoor-air requirement", ["ventilation.hygiene_related_outdoor_air_flow"]="Hygienic outdoor air per person", ["ventilation.process_related_outdoor_air_flow"]="Process-related outdoor-air rate",
        ["ventilation.ventilation_power"]="Reference ventilation electrical power density", ["ventilation.schedule_ventilation"]="Ventilation runtime schedule", ["ventilation.schedule_ventilation_air"]="Outdoor-air schedule", ["ventilation.schedule_ventilation_power"]="Fan-power schedule", ["ventilation.schedule_ventilation_fan"]="Fan control schedule", ["ventilation.airflow_control_strategy"]="Airflow control strategy", ["ventilation.ventilation_control_type"]="Resolved ventilation control type", ["ventilation.ventilation_full_load_hours"]="Ventilation full-load hours per day", ["ventilation.ventilation_annual_hours"]="Equivalent annual ventilation hours", ["ventilation.ventilation_electricity_annual_hours"]="Equivalent annual fan hours", ["ventilation.ventilation_annual_power"]="Annual reference ventilation electricity", ["ventilation.fan_power"]="Reference specific fan power", ["ventilation.heat_recovery_efficiency"]="Reference heat-recovery temperature efficiency", ["ventilation.heat_recovery_system_efficiency"]="Reference system heat-recovery efficiency", ["ventilation.infiltration"]="Reference infiltration air-change rate",
        ["water.reference_unit"]="DHW reference unit", ["water.dhw_demand_per_unit_l_d"]="DHW demand per reference unit", ["water.units_per_person"]="Reference units per person", ["water.water_to_dhw_ratio"]="Total-water / DHW ratio", ["water.hot_water_temperature_c"]="Hot-water reference temperature", ["water.cold_water_temperature_c"]="Cold-water reference temperature", ["water.dhw_demand_per_person_l_d"]="DHW demand per person", ["water.water_demand_per_person_l_d"]="Total water demand per person", ["water.annual_dhw_volume_l_m2_year"]="Annual DHW volume", ["water.annual_water_volume_l_m2_year"]="Annual total water volume", ["water.annual_dhw_energy_kwh_m2_year"]="Annual reference DHW energy"
    };

    private static readonly Dictionary<string,string> UnitOverrides=new(StringComparer.Ordinal)
    {
        ["calendar.days_off_per_week"]="d/week", ["calendar.non_usage_days_per_year"]="d/a", ["calendar.usage_days_per_year"]="d/a",
        ["people.occupancy_usage_hours"]="h/d", ["people.occupancy_full_load_hours"]="h/d",
        ["equipment.equipment_day_full_load_hours"]="h/d", ["equipment.equipment_off_day_full_load_hours"]="h/d", ["equipment.equipment_daily_energy"]="Wh/(m²·d)",
        ["lighting.usage_hours_day"]="h/d", ["lighting.usage_hours_night"]="h/d", ["lighting.usage_hours_total"]="h/d",
        ["daylight.t_light_min"]="h/d", ["daylight.t_light_11"]="h/d", ["daylight.t_light_present"]="h/d",
        ["ventilation.hygiene_related_outdoor_air_flow"]="m³/(h·person)", ["ventilation.infiltration"]="1/h", ["ventilation.fan_power"]="W/(m³/h)",
        ["water.dhw_demand_per_unit_l_d"]="L/(unit·d)", ["water.dhw_demand_per_person_l_d"]="L/(person·d)", ["water.water_demand_per_person_l_d"]="L/(person·d)"
    };

    public static Sia2024CanonicalProfileView Resolve(string profileId,Sia2024Scenario scenario,Sia2024CanonicalOverrides? overrides=null)
    {
        var input=Sia2024UserCodeProfileLibrary.RawScenarioInput(profileId,scenario);
        var sourceResolved=Sia2024UserCodeProfileLibrary.RawScenarioResolved(profileId,scenario);
        var root=(JsonNode.Parse(input.GetRawText()) as JsonObject) ?? throw new InvalidOperationException("SIA input snapshot is not an object.");
        overrides??=new Sia2024CanonicalOverrides();
        foreach(var x in overrides.Scalars) SetNumber(root,x.Key,x.Value);
        foreach(var x in overrides.Vectors) SetArray(root,x.Key,x.Value);
        Recalculate(root);
        var fields=new List<Sia2024CanonicalField>();
        var schedules=new List<Sia2024CanonicalSchedule>();
        Flatten(root,string.Empty,fields,schedules,input,overrides,sourceResolved);
        return new(root,fields,schedules);
    }


    public static EpbOccupancyOperatingProfile MaterializeOperatingProfile(Sia2024RoomProfile room,Sia2024Scenario scenario,Sia2024CanonicalOverrides overrides)
    {
        ArgumentNullException.ThrowIfNull(room);ArgumentNullException.ThrowIfNull(overrides);
        var view=Resolve(room.Id,scenario,overrides);var r=view.Resolved;
        var area=Num(r,"people.area_per_person");
        double? PerArea(double? value)=>area is >0d&&value.HasValue?value.Value/area.Value:null;
        var sensibleH=Num(r,"people.sensible_heat_emission.heating_case");var sensibleC=Num(r,"people.sensible_heat_emission.cooling_case");
        var moistureH=Num(r,"people.moisture_production_person.heating_case");var moistureC=Num(r,"people.moisture_production_person.cooling_case");
        var co2=Num(r,"people.co2_emission");var total=Num(r,"people.total_heat_emission");
        var daysOff=(int)Math.Round(Num(r,"calendar.days_off_per_week")??0d);var days=Math.Clamp(7-daysOff,0,7);
        var occ=Arr(r,"people.schedule_occupancy");var equip=Arr(r,"equipment.schedule_equipment");var light=Arr(r,"lighting.schedule_lighting");
        if(occ.Count!=24)occ=Enumerable.Repeat(0d,24).ToArray();if(equip.Count!=24)equip=Enumerable.Repeat(0d,24).ToArray();if(light.Count!=24)light=occ;
        var opHours=Enumerable.Range(0,24).Where(i=>occ[i]>0d).ToArray();var start=opHours.Length==0?0d:opHours.Min();var end=opHours.Length==0?0d:opHours.Max()+1d;var breaks=Math.Max(0d,(end-start)-occ.Count(x=>x>0d));var hoursPerDay=occ.Sum();
        var weekday=new EpbHourlyDiversityProfile(occ,equip,light);var weekend=new EpbHourlyDiversityProfile(Enumerable.Repeat(occ.Min(),24).ToArray(),Enumerable.Repeat(equip.Min(),24).ToArray(),Enumerable.Repeat(light.Min(),24).ToArray());
        var source=new EpbSourceReference("SIA2024_USER_CODE_PROFILE_LIBRARY",null,EvidenceStatus:EpbSourceEvidenceStatus.ExternalDependency,Note:$"{Sia2024UserCodeProfileLibrary.DatasetId}; profile={room.Id}; scenario={scenario}; canonical dependency resolver; user-supplied code, not verified normative SIA text.");
        EpbProcessLoadReference? process=null;var processPower=Num(r,"equipment.process_systems_power");if(processPower is >0d){process=new EpbProcessLoadReference(processPower.Value,EpbProcessLoadScheduleKind.ApplianceSchedule,0d,$"SIA2024 canonical resolver; scenario={scenario}.",source);process.Validate();}
        var buildingAir=Num(r,"ventilation.ventilation_rate_building");var processAir=Num(r,"ventilation.process_related_outdoor_air_flow");var personAir=Num(r,"ventilation.ventilation_rate_person");EpbVentilationRequirementReference? ventReq=null;if((buildingAir??0)>0||(processAir??0)>0||(personAir??0)>0){ventReq=new EpbVentilationRequirementReference(buildingAir/3.6,processAir/3.6,personAir/3.6,$"SIA2024 canonical resolver; scenario={scenario}; IAQ/LPB/person/process requirement evidence; actual airflow still requires an explicit ventilation owner.",source);ventReq.Validate();}
        EpbLightingRuntimeControl? control=null;var lux=Num(r,"lighting.illuminance");if(lux is >0d){control=new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.DaylightResponsive,lux.Value,0d,$"SIA2024 canonical resolver; presence={Str(r,"daylight.presence_type")??"UNRESOLVED"}",source){ReferenceVisibleTransmittance=Num(r,"building_physics.light_transmission_factor"),SourceAvailability24=Arr(r,"lighting.usage_hours_total_profile").ToArray()};control.Validate();}
        EpbVentilationRuntimeProfile? ventRuntime=null;var vent=Arr(r,"ventilation.schedule_ventilation");if(vent.Count==24&&vent.Any(x=>x>1e-12)){var weekendVent=Enumerable.Repeat(vent.Min(),24).ToArray();ventRuntime=new EpbVentilationRuntimeProfile(EpbVentilationRuntimeProfileKind.SourceSchedule,vent,weekendVent,$"SIA2024 canonical resolver; scenario={scenario}.",source){Holiday24=weekendVent};ventRuntime.Validate();}
        var heat=Num(r,"climate.design_temperature.heating_case")??21d;var cool=Num(r,"climate.design_temperature.cooling_case");
        return new EpbOccupancyOperatingProfile(room.Id,room.DisplayName,start,end,breaks,days,hoursPerDay,hoursPerDay*days*52d,area,PerArea(total),PerArea((sensibleH+sensibleC)/2d),Num(r,"equipment.electrical_power_equipment"),Num(r,"lighting.power_lighting"),PerArea((moistureH+moistureC)/2d),PerArea(co2),heat,cool,heat,cool,null,null,null,null,null,lux,Num(r,"water.annual_dhw_volume_l_m2_year"),weekday,weekend,source)
        {Holiday=weekend,MonthlyScheduleModifiers=Arr(r,"calendar.monthly_simultaneous_profile").ToArray(),LightingRuntimeControl=control,VentilationRuntimeProfile=ventRuntime,ProcessLoadReference=process,VentilationRequirementReference=ventReq,
          HumanPhysiology= Num(r,"people.activity_level") is { } personMet && Num(r,"people.clothing.heating_case") is { } heatingClo && Num(r,"people.clothing.cooling_case") is { } coolingClo && Num(r,"climate.design_temperature.heating_case") is { } heatingRef && Num(r,"climate.design_temperature.cooling_case") is { } coolingRef
              ? new EpbSiaHumanPhysiology(personMet,heatingClo,coolingClo,heatingRef,coolingRef,0d,
                  $"MODEL:SIA2024_USER_CODE:{room.Id}:{scenario}:MET_CLO") : null};
    }

    private static void Recalculate(JsonObject root)
    {
        ProcessDimensions(root);
        ProcessCalendar(root);
        ProcessPeople(root);
        ProcessEquipment(root);
        ProcessLighting(root);
        ProcessDaylight(root);
        ProcessVentilation(root);
        ProcessWater(root);
    }

    private static void ProcessDimensions(JsonObject root)
    {
        var l=Num(root,"dimensions.room_length");var d=Num(root,"dimensions.room_depth");var h=Num(root,"dimensions.room_height");
        var walls=Num(root,"dimensions.external_walls");var gross=Num(root,"dimensions.gross_to_net_factor");
        var glass=Num(root,"dimensions.glass_percentage");var frame=Num(root,"dimensions.reduction_factor_window_frame");
        if(l is null||d is null||h is null||walls is null||gross is null||gross<=0||glass is null||frame is null||frame<=0)return;
        var wl=Math.Abs(l.Value-d.Value)>1e-12?walls.Value-1d:walls.Value;var wd=Math.Abs(l.Value-d.Value)>1e-12?1d:0d;
        SetNumber(root,"dimensions.external_walls_length",wl);SetNumber(root,"dimensions.external_walls_depth",wd);
        var floor=l.Value*d.Value;var env=(l.Value*wl+d.Value*wd)*h.Value/gross.Value;
        var wgr=glass.Value/frame.Value/100d;var ga=l.Value*h.Value*glass.Value/100d/gross.Value;var wa=ga/frame.Value;
        SetNumber(root,"dimensions.net_floor_area",floor);SetNumber(root,"dimensions.thermal_envelope_area",env);
        SetNumber(root,"dimensions.window_to_gross_facade_ratio",wgr);SetNumber(root,"dimensions.glass_area",ga);
        SetNumber(root,"dimensions.window_area",wa);SetNumber(root,"dimensions.opaque_area",env-wa);SetNumber(root,"dimensions.glass_to_floor_ratio",floor>0?ga/floor:0d);
    }

    private static void ProcessCalendar(JsonObject root)
    {
        var off=Num(root,"calendar.days_off_per_week");var m=Arr(root,"calendar.monthly_simultaneous_profile");if(off is null)return;
        var non=52d*off.Value;SetNumber(root,"calendar.non_usage_days_per_year",non);SetNumber(root,"calendar.usage_days_per_year",365d-non);
        if(m.Count>0)SetNumber(root,"calendar.simultaneous_factor",m.Average());
    }

    private static void ProcessPeople(JsonObject root)
    {
        var area=Num(root,"people.area_per_person");var met=Num(root,"people.activity_level");var occ=Arr(root,"people.schedule_occupancy");
        var tc=Num(root,"climate.design_temperature.cooling_case");var th=Num(root,"climate.design_temperature.heating_case");
        var rhc=Num(root,"climate.relative_humidity.cooling_case");var rhh=Num(root,"climate.relative_humidity.heating_case");
        var cloc=Num(root,"people.clothing.cooling_case");var cloh=Num(root,"people.clothing.heating_case");
        if(met.HasValue)SetNumber(root,"people.co2_emission",17d*met.Value);
        if(area is >0d)SetNumber(root,"people.occupancy_density",1d/area.Value);
        if(occ.Count==24){SetNumber(root,"people.occupancy_usage_hours",occ.Count(x=>x>0d));SetNumber(root,"people.occupancy_full_load_hours",occ.Sum());}
        if(tc is null||th is null||rhc is null||rhh is null||cloc is null||cloh is null||met is null)return;
        static double Air(double t)=>Math.Round(t>0?0.001*t*t-0.036*t+0.439:0d,3);
        var vc=Air(tc.Value);var vh=Air(th.Value);SetNumber(root,"climate.air_velocity.cooling_case",vc);SetNumber(root,"climate.air_velocity.heating_case",vh);
        var gc=CalculatePerson(cloc.Value,met.Value,0,tc.Value,tc.Value,vc,rhc.Value);var gh=CalculatePerson(cloh.Value,met.Value,0,th.Value,th.Value,vh,rhh.Value);
        SetNumber(root,"people.total_heat_emission",gc.Total);SetNumber(root,"people.sensible_heat_emission.cooling_case",gc.Sensible);SetNumber(root,"people.sensible_heat_emission.heating_case",gh.Sensible);
        SetNumber(root,"people.moisture_production_person.cooling_case",gc.Moisture);SetNumber(root,"people.moisture_production_person.heating_case",gh.Moisture);
        var dens=Num(root,"people.occupancy_density");if(dens.HasValue){var specific=(gc.Sensible+gh.Sensible)/2d*dens.Value;SetNumber(root,"people.specific_sensible_heat_emission",specific);if(occ.Count==24){var heatSchedule=occ.Select(x=>x*specific).ToArray();SetArray(root,"people.schedule_occupancy_heat",heatSchedule);SetArray(root,"people.schedule_occupancy_sensible_heat_emission",heatSchedule);}}
    }

    private static void ProcessEquipment(JsonObject root)
    {
        var p=Num(root,"equipment.electrical_power_equipment");var process=Num(root,"equipment.process_systems_power")??0d;var s=Arr(root,"equipment.schedule_equipment");
        var use=Num(root,"calendar.usage_days_per_year");var non=Num(root,"calendar.non_usage_days_per_year");var f=Num(root,"calendar.simultaneous_factor");
        if(p is null||s.Count!=24||use is null||non is null||f is null)return;
        SetNumber(root,"equipment.heat_gain_equipment",p.Value);var steady=s.Min();var day=s.Sum();var off=24d*steady;
        SetNumber(root,"equipment.equipment_steady_state_load",steady);SetNumber(root,"equipment.equipment_day_full_load_hours",day);SetNumber(root,"equipment.equipment_off_day_full_load_hours",off);
        SetNumber(root,"equipment.equipment_daily_energy",day*p.Value);var ah=f.Value*(use.Value*day+non.Value*off);SetNumber(root,"equipment.equipment_annual_hours",ah);
        SetNumber(root,"equipment.equipment_annual_energy",ah*p.Value);SetNumber(root,"equipment.process_annual_energy",ah*process);SetNumber(root,"equipment.equipment_process_annual_energy",ah*(p.Value+process));
        SetArray(root,"equipment.schedule_equipment_power",s.Select(x=>x*(p.Value+process)).ToArray());SetArray(root,"equipment.schedule_equipment_heat",s.Select(x=>x*p.Value).ToArray());
    }

    private static void ProcessLighting(JsonObject root)
    {
        var lux=Num(root,"lighting.illuminance");var k0=Num(root,"lighting.correction_factor_k0");var l=Num(root,"dimensions.room_length");var d=Num(root,"dimensions.room_depth");var h=Num(root,"dimensions.room_height");var plane=Num(root,"lighting.evaluation_plane");var maint=Num(root,"lighting.maintenance_factor");var efficacy=Num(root,"lighting.lamp_luminous_efficacy");
        var occ=Arr(root,"people.schedule_occupancy");if(lux is null||k0 is null||l is null||d is null||h is null||plane is null||maint is null||efficacy is null||maint<=0||efficacy<=0)return;
        var reference=lux.Value*k0.Value;SetNumber(root,"lighting.reference_illuminance",reference);var denom=(h.Value-plane.Value)*(l.Value+d.Value);if(Math.Abs(denom)<1e-12)return;var ri=l.Value*d.Value/denom;SetNumber(root,"lighting.room_index",ri);
        var type=Str(root,"building_physics.type");var re=(string.Equals(type,"Target",StringComparison.OrdinalIgnoreCase)?1.35:1.25)*(1d-1d/(ri+1d));SetNumber(root,"lighting.room_efficiency_factor",re);
        if(occ.Count==24){var day=occ.Skip(7).Take(11).Count(x=>x>0d);SetNumber(root,"lighting.usage_hours_day",day);var residential=Bool(root,"lighting.is_residential")??false;var server=Bool(root,"lighting.is_server_or_cooling")??false;var avail=residential?Enumerable.Range(0,24).Select(i=>i>=7&&i<=20&&occ[i]>0?1d:0d).ToArray():occ.Select(x=>x>0?1d:0d).ToArray();SetArray(root,"lighting.usage_hours_total_profile",avail);var total=avail.Sum();SetNumber(root,"lighting.usage_hours_total",total);SetNumber(root,"lighting.usage_hours_night",server?0d:Math.Max(0,total-day));}
        if(re>0)SetNumber(root,"lighting.power_lighting",reference/(maint.Value*re*efficacy.Value));
    }

    private static void ProcessDaylight(JsonObject root)
    {
        var presence=Str(root,"daylight.presence_type");var pc=Num(root,"daylight.correction_factor_presence_control");if(pc is null){pc=presence switch{"DP"=>1d,"NP"=>0.5,"SP"=>0.4,_=>1d};SetNumber(root,"daylight.correction_factor_presence_control",pc.Value);}
        var tau=Num(root,"building_physics.light_transmission_factor");var h=Num(root,"dimensions.room_height");var hst=Num(root,"daylight.h_st_light");var ab=Num(root,"daylight.a_b_light");var refLux=Num(root,"lighting.reference_illuminance");var gfr=Num(root,"dimensions.glass_to_floor_ratio");var kc=Num(root,"daylight.k_c_light");var kre=Num(root,"daylight.k_re_light");var ksp1=Num(root,"daylight.k_sp1_light");var ksp2=Num(root,"daylight.k_sp2_light");var ksur=Num(root,"daylight.k_sur_light");var sim=Num(root,"daylight.simultaneity_factor");var day=Num(root,"lighting.usage_hours_day");var night=Num(root,"lighting.usage_hours_night");
        if(tau is null||tau<=0||h is null||hst is null||ab is null||refLux is null||gfr is null||kc is null||kre is null||ksp1 is null||ksp2 is null||ksur is null||sim is null||day is null||night is null)return;
        SetNumber(root,"daylight.k_t_light",0.7/tau.Value);var den=h.Value-hst.Value-1.8;if(Math.Abs(den)<1e-12)return;var kli=0.8+0.2/den;var kb=Math.Min(2d,1d/(1d-0.25*ab.Value));var gmax=Math.Max(0.175,0.35*(0.375+refLux.Value/800d));SetNumber(root,"daylight.k_li_light",kli);SetNumber(root,"daylight.k_b_light",kb);SetNumber(root,"daylight.glass_ratio_max_daylight",gmax);
        var tmin=Math.Min(11d,2d*kc.Value*kre.Value*(0.7/tau.Value)*Math.Max(kli,kb)*ksp1.Value*ksp2.Value*ksur.Value);SetNumber(root,"daylight.t_light_min",tmin);
        var t11=gfr.Value>gmax?tmin:0.5*((11d-tmin)*Math.Cos(Math.PI*gfr.Value/gmax)+(11d+tmin));SetNumber(root,"daylight.t_light_11",t11);var tp=pc.Value*(t11*day.Value/11d+night.Value)*sim.Value;SetNumber(root,"daylight.t_light_present",tp);
        var use=Num(root,"calendar.usage_days_per_year");var sf=Num(root,"calendar.simultaneous_factor");var power=Num(root,"lighting.power_lighting");if(use.HasValue&&sf.HasValue&&power.HasValue){var hours=use.Value*tp*sf.Value;SetNumber(root,"lighting.lighting_annual_hours",hours);SetNumber(root,"lighting.lighting_annual_energy",power.Value*hours);}
        var occ=Arr(root,"people.schedule_occupancy");var avail=Arr(root,"lighting.usage_hours_total_profile");if(occ.Count==24&&avail.Count==24){var schedule=LightingSchedule(tp,occ,avail);SetArray(root,"lighting.schedule_lighting",schedule);if(power.HasValue)SetArray(root,"lighting.schedule_lighting_power",schedule.Select(x=>x*power.Value).ToArray());}
    }

    private static void ProcessVentilation(JsonObject root)
    {
        var iaq=Num(root,"ventilation.indoor_air_quality_category");var emission=Num(root,"ventilation.emission_category");var co2=Num(root,"people.co2_emission");var density=Num(root,"people.occupancy_density")??0d;var explicitNonPerson=Num(root,"ventilation.ventilation_rate_non_person")??0d;var process=Num(root,"ventilation.process_related_outdoor_air_flow")??0d;
        if(iaq is null||emission is null||co2 is null)return;
        // Preserve the intent of the supplied SIA source before its two debug/simplification overwrites:
        // IAQ category owns the CO2 excess criterion; LPB emission category scales the building-emission airflow.
        // An explicit profile non-person rate is retained as a lower bound instead of being double-counted.
        var iaqClass=Math.Clamp((int)Math.Round(iaq.Value),1,4);var emissionClass=Math.Clamp((int)Math.Round(emission.Value),1,3);
        var maxCo2=iaqClass switch{1=>550d,2=>800d,3=>1350d,_=>1350d};SetNumber(root,"ventilation.max_co2_concentration",maxCo2);
        var hygienic=co2.Value/(maxCo2*1e-6)/1000d;SetNumber(root,"ventilation.hygiene_related_outdoor_air_flow",hygienic);var person=hygienic*density;SetNumber(root,"ventilation.ventilation_rate_person",person);
        // Re-activate the source-code branch immediately before its later "Simplified as per original logic" overwrite:
        // vent_building_map is indexed by the building-emission category (LPB 1..3), and the same LPB
        // category applies the source pollution factor. The persisted ventilation_rate_non_person remains
        // a transparent explicit lower bound so a profile-specific requirement is never reduced silently.
        var sourceBuildingLpsM2=emissionClass switch{1=>1.0d,2=>0.7d,3=>0.4d,_=>0.7d};
        var pollutionFactor=emissionClass switch{1=>0.5d,3=>2.0d,_=>1.0d};
        var categoryBuilding=3.6d*pollutionFactor*sourceBuildingLpsM2;
        var building=Math.Max(explicitNonPerson,categoryBuilding);SetNumber(root,"ventilation.ventilation_rate_building",building);var total=person+building+process;SetNumber(root,"ventilation.ventilation_rate_total",total);
        var control=Str(root,"ventilation.airflow_control_strategy");var type=Str(root,"building_physics.type")??"Standard";if(!string.Equals(control,"kein",StringComparison.OrdinalIgnoreCase)){control=type switch{"Target"=>total<3?"IDA-C4":"IDA-C6","Existing"=>total<3?"IDA-C3":"IDA-C4",_=>total<3?"IDA-C3":total<6?"IDA-C4":"IDA-C6"};SetString(root,"ventilation.airflow_control_strategy",control);}control??="kein";
        var occ=Arr(root,"people.schedule_occupancy");if(occ.Count!=24)return;var sched=VentilationSchedule(occ,control);SetArray(root,"ventilation.schedule_ventilation",sched);SetArray(root,"ventilation.schedule_ventilation_air",sched.Select(x=>x*total).ToArray());
        double[] fan;string controlType;if(control=="IDA-C3"){fan=sched.ToArray();controlType="einstufig";}else if(control=="IDA-C4"){fan=sched.Select(x=>Math.Pow(x,2.5)).ToArray();controlType="zweistufig";}else if(control=="IDA-C6"){fan=sched.Select(x=>Math.Pow(x,1.5)).ToArray();controlType="stufenlos";}else{fan=new double[24];controlType="kein";}SetString(root,"ventilation.ventilation_control_type",controlType);SetArray(root,"ventilation.schedule_ventilation_fan",fan);
        var days=Num(root,"calendar.usage_days_per_year");var fp=Num(root,"ventilation.fan_power");if(days.HasValue){SetNumber(root,"ventilation.ventilation_annual_hours",days.Value*sched.Sum());SetNumber(root,"ventilation.ventilation_electricity_annual_hours",days.Value*fan.Sum());}if(fp.HasValue){var vp=total*fp.Value;SetNumber(root,"ventilation.ventilation_power",vp);SetArray(root,"ventilation.schedule_ventilation_power",fan.Select(x=>x*total).ToArray());var eh=Num(root,"ventilation.ventilation_electricity_annual_hours");if(eh.HasValue)SetNumber(root,"ventilation.ventilation_annual_power",eh.Value*vp);}
    }

    private static void ProcessWater(JsonObject root)
    {
        var du=Num(root,"water.dhw_demand_per_unit_l_d");var up=Num(root,"water.units_per_person");var ratio=Num(root,"water.water_to_dhw_ratio");var area=Num(root,"people.area_per_person");var days=Num(root,"calendar.usage_days_per_year");var sf=Num(root,"calendar.simultaneous_factor");
        double? dp=null;if(du.HasValue&&up.HasValue){dp=du.Value*up.Value;SetNumber(root,"water.dhw_demand_per_person_l_d",dp.Value);}double? water=null;if(dp.HasValue&&ratio.HasValue){water=dp.Value*ratio.Value;SetNumber(root,"water.water_demand_per_person_l_d",water.Value);}if(dp.HasValue&&area is >0&&days.HasValue&&sf.HasValue){var v=dp.Value*days.Value*sf.Value/area.Value;SetNumber(root,"water.annual_dhw_volume_l_m2_year",v);var hot=Num(root,"water.hot_water_temperature_c")??60d;var cold=Num(root,"water.cold_water_temperature_c")??10d;SetNumber(root,"water.annual_dhw_energy_kwh_m2_year",v*(hot-cold)*4.187/3600d);}if(water.HasValue&&area is >0&&days.HasValue&&sf.HasValue)SetNumber(root,"water.annual_water_volume_l_m2_year",water.Value*days.Value*sf.Value/area.Value);
    }

    private static (double Total,double Sensible,double Moisture) CalculatePerson(double clo,double met,double wme,double ta,double tr,double vel,double rh)
    {
        var pa=rh*10d*Math.Exp(16.6536-4030.183/(ta+235d));var icl=0.155*clo;var m=met*58.15;var w=wme*58.15;var mw=m-w;var fcl=icl<=0.078?1+1.29*icl:1.05+0.645*icl;var hcf=12.1*Math.Sqrt(vel);var taa=ta+273d;var tra=tr+273d;var tcla=taa+(35.5-ta)/(3.5*(icl+0.1));var p1=icl*fcl;var p2=p1*3.96;var p3=p1*100;var p4=p1*taa;var p5=308.7-0.028*mw+p2*Math.Pow(tra/100d,4);var xn=tcla/100d;
        double hc=0;for(var i=0;i<150;i++){var xf=xn;var hcn=2.38*Math.Pow(Math.Abs(100*xf-taa),0.25);hc=Math.Max(hcf,hcn);var next=(p5+p4*hc-p2*Math.Pow(xf,4))/(100+p3*hc);if(Math.Abs(next-xf)<=0.00015){xn=next;break;}xn=next;}var tcl=100*xn-273d;var hl1=3.05e-3*(5733-6.99*mw-pa);var hl2=mw>58.15?0.42*(mw-58.15):0;_ = hl2;var hl3=1.7e-5*m*(5867-pa);var hl4=0.0014*m*(34-ta);var hl5=3.96*fcl*(Math.Pow(xn,4)-Math.Pow(tra/100d,4));var hl6=fcl*hc*(tcl-ta);const double skin=1.85;var qmet=skin*mw;var qvap=skin*(hl1+hl3);var qsens=skin*(hl4+hl6)+skin*hl5;var qsweat=qmet-(qsens+qvap);var vapour=(qvap+qsweat)/2.43e6;return(Math.Round(qmet,3),Math.Round(qsens,3),Math.Round(3600*1000*vapour,3));
    }

    private static double[] LightingSchedule(double target,IReadOnlyList<double> occ,IReadOnlyList<double> avail)
    {
        if(target<=0)return new double[24];if(target>=occ.Sum())return occ.ToArray();var inv=new[]{1d,1,1,1,1,1,.8,.6,.4,.2,.1,.05,.05,.1,.2,.4,.6,.8,1,1,1,1,1,1};var need=Enumerable.Range(0,24).Select(i=>occ[i]*inv[i]*avail[i]).ToArray();var factor=1d;var result=new double[24];for(var k=0;k<10;k++){for(var i=0;i<24;i++)result[i]=Math.Clamp(need[i]*factor,0,1);var sum=result.Sum();if(Math.Abs(sum-target)<1e-6)break;if(sum>0)factor*=target/sum;}return result;
    }

    private static double[] VentilationSchedule(IReadOnlyList<double> occ,string control)
    {
        var a=new double[24];for(var i=0;i<24;i++){bool near=false;for(var j=-2;j<=2;j++)if(occ[(i+j+24)%24]>0){near=true;break;}if(!near){a[i]=0;continue;}a[i]=control switch{"IDA-C6"=>occ[i]>0?Math.Max(occ[i],.25):.25,"IDA-C4"=>occ[i]>.5?1:.667,"IDA-C3"=>1,_=>occ[i]>0?1:0};}return a;
    }

    private static void Flatten(JsonObject resolved,string prefix,List<Sia2024CanonicalField> fields,List<Sia2024CanonicalSchedule> schedules,JsonElement input,Sia2024CanonicalOverrides ov,JsonElement sourceResolved)
    {
        foreach(var kv in resolved)
        {
            var path=string.IsNullOrEmpty(prefix)?kv.Key:$"{prefix}.{kv.Key}";if(kv.Value is JsonObject child){Flatten(child,path,fields,schedules,input,ov,sourceResolved);continue;}if(kv.Value is JsonArray arr)
            {
                if(arr.Count is 12 or 24 && arr.All(x=>x is JsonValue)){var values=arr.Select(x=>x?.GetValue<double>()??0d).ToArray();var source=HasInput(input,path);var vectorOverridden=ov.Vectors.ContainsKey(path);var derivedSchedule=DerivedPaths.Contains(path);schedules.Add(new("SCHEDULES",path,Label(path),values,vectorOverridden?"OVERRIDE":derivedSchedule?"DERIVED":source?"SOURCE":"DERIVED",Role(path),source&&!derivedSchedule&&IsEditable(path),Note(path)));}continue;
            }
            if(kv.Value is not JsonValue value)continue;
            double? number=null;string? text=null;try{number=value.GetValue<double>();}catch{try{text=value.GetValue<string>();}catch{try{text=value.GetValue<bool>().ToString();}catch{}}}
            var sourceInput=HasInput(input,path);var overridden=ov.Scalars.ContainsKey(path);var derivedScalar=DerivedPaths.Contains(path);var section=Section(path);var origin=overridden?"OVERRIDE":derivedScalar?"DERIVED":sourceInput?"SOURCE":"DERIVED";var role=Role(path);var unit=Unit(path);if(number.HasValue&&NeedsKwh(path)){number/=1000d;unit="kWh/(m²·a)";}fields.Add(new(section,path,Label(path),number,text,unit,origin,role,number.HasValue&&!derivedScalar&&sourceInput&&IsEditable(path),Note(path)));
        }
    }

    private static string Section(string path)
    {
        if(DerivedAnnualEnergyPaths.Contains(path))return "DERIVED REFERENCE ENERGY";
        var root=path.Split('.')[0];return root switch{"dimensions"=>"REFERENCE ROOM & GEOMETRY","building_physics"=>"REFERENCE BUILDING PHYSICS","climate"=>"INDOOR CLIMATE & COMFORT","people" or "calendar"=>"OCCUPANCY & CALENDAR","equipment"=>"EQUIPMENT & INTERNAL GAINS","lighting" or "daylight"=>"LIGHTING & DAYLIGHT","ventilation"=>"VENTILATION & IAQ","water"=>"DHW & WATER",_=>"GENERAL & PROVENANCE"};
    }
    private static string Role(string path)
    {
        if(path.StartsWith("dimensions.")||path.StartsWith("building_physics."))return "REFERENCE";
        if(path.StartsWith("daylight."))return "REFERENCE";
        if(path is "ventilation.fan_power" or "ventilation.heat_recovery_efficiency" or "ventilation.heat_recovery_system_efficiency" or "ventilation.ventilation_power" or "ventilation.ventilation_annual_power")return "REFERENCE / SYSTEM";
        if(DerivedAnnualEnergyPaths.Contains(path)||path.StartsWith("lighting.room_")||path=="lighting.power_lighting")return "REFERENCE";
        return "ACTIVE PROFILE";
    }
    private static bool IsEditable(string path)
    {
        if(path.StartsWith("building_physics."))return false;
        if(path is "ventilation.fan_power" or "ventilation.heat_recovery_efficiency" or "ventilation.heat_recovery_system_efficiency")return false;
        return true;
    }
    private static string? Note(string path)=>path.StartsWith("building_physics.")?"SIA scenario reference only; actual envelope remains owned by Construction/Window/Solar Protection.":path is "ventilation.fan_power" or "ventilation.heat_recovery_efficiency" or "ventilation.heat_recovery_system_efficiency"?"SIA reference-system value only; actual ventilation system remains owned by Systems.":DerivedAnnualEnergyPaths.Contains(path)?"Reference-profile result; not the calculated energy use of the actual building.":null;
    private static bool NeedsKwh(string path)=>path is "equipment.equipment_annual_energy" or "equipment.process_annual_energy" or "equipment.equipment_process_annual_energy" or "lighting.lighting_annual_energy" or "ventilation.ventilation_annual_power";
    private static string Unit(string p)
    {
        if(UnitOverrides.TryGetValue(p,out var exact))return exact;
        if(p.Contains("temperature",StringComparison.OrdinalIgnoreCase)||p.EndsWith("_c",StringComparison.OrdinalIgnoreCase))return "°C";
        if(p.Contains("relative_humidity"))return "%";if(p.Contains("air_velocity"))return "m/s";if(p.Contains("area_per_person"))return "m²/person";if(p.Contains("occupancy_density"))return "person/m²";if(p.Contains("activity_level"))return "met";if(p.Contains("clothing"))return "clo";if(p.Contains("co2_emission"))return "L/(h·person)";if(p.Contains("co2_concentration"))return "ppm";if(p.Contains("heat_emission")&&p.Contains("specific"))return "W/m²";if(p.Contains("heat_emission"))return "W/person";if(p.Contains("moisture_production_person"))return "g/h";if(p.Contains("moisture_production_non_person"))return "g/(h·m²)";if(p.Contains("u_value"))return "W/(m²K)";if(p.Contains("heat_storage_capacity"))return "Wh/(m²K)";if(p.Contains("shading_activation_threshold"))return "W/m²";if(p.EndsWith("room_length")||p.EndsWith("room_depth")||p.EndsWith("room_height")||p.Contains("evaluation_plane")||p.Contains("h_st_light")||p.Contains("a_b_light"))return "m";if(p.Contains("area")&&p.StartsWith("dimensions."))return "m²";if(p.Contains("percentage"))return "%";if(p.Contains("illuminance"))return "lx";if(p.Contains("luminous_efficacy"))return "lm/W";if(p.Contains("ventilation_rate")||p.Contains("process_related_outdoor_air_flow"))return "m³/(h·m²)";if(p.Contains("annual_hours"))return "h/a";if(p.Contains("volume_l_m2_year"))return "L/(m²·a)";if(p.Contains("energy_kwh"))return "kWh/(m²·a)";if(p.Contains("power")||p.Contains("gain"))return "W/m²";return string.Empty;
    }
    private static string Label(string path)
    {
        if(LabelOverrides.TryGetValue(path,out var exact))return exact;
        if(path.EndsWith(".cooling_case",StringComparison.Ordinal))return Label(path[..path.LastIndexOf('.')])+" · cooling";
        if(path.EndsWith(".heating_case",StringComparison.Ordinal))return Label(path[..path.LastIndexOf('.')])+" · heating";
        var name=path.Split('.').Last();
        var words=name.Split('_',StringSplitOptions.RemoveEmptyEntries).Select(w=>w.ToUpperInvariant() switch
        {
            "CO2"=>"CO₂","DHW"=>"DHW","IAQ"=>"IAQ","RLT"=>"RLT","U"=>"U","G"=>"g","M2"=>"m²","W"=>"W","K0"=>"k₀",
            _=>char.ToUpperInvariant(w[0])+w[1..]
        });
        return string.Join(" ",words);
    }

    private static bool HasInput(JsonElement root,string path){var e=root;foreach(var p in path.Split('.')){if(e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty(p,out e))return false;}return e.ValueKind!=JsonValueKind.Null;}
    private static JsonNode? Node(JsonObject root,string path){JsonNode? n=root;foreach(var p in path.Split('.')){if(n is not JsonObject o||!o.TryGetPropertyValue(p,out n))return null;}return n;}
    private static JsonObject Parent(JsonObject root,string path,out string leaf){var parts=path.Split('.');leaf=parts[^1];JsonObject cur=root;foreach(var p in parts[..^1]){if(cur[p] is not JsonObject next){next=new JsonObject();cur[p]=next;}cur=next;}return cur;}
    private static double? Num(JsonObject root,string path){try{return Node(root,path)?.GetValue<double>();}catch{return null;}}
    private static string? Str(JsonObject root,string path){try{return Node(root,path)?.GetValue<string>();}catch{return null;}}
    private static bool? Bool(JsonObject root,string path){try{return Node(root,path)?.GetValue<bool>();}catch{return null;}}
    private static IReadOnlyList<double> Arr(JsonObject root,string path){if(Node(root,path) is not JsonArray a)return Array.Empty<double>();var list=new List<double>();foreach(var n in a){try{list.Add(n?.GetValue<double>()??0d);}catch{return Array.Empty<double>();}}return list;}
    private static void SetNumber(JsonObject root,string path,double value){var p=Parent(root,path,out var leaf);p[leaf]=value;}
    private static void SetString(JsonObject root,string path,string value){var p=Parent(root,path,out var leaf);p[leaf]=value;}
    private static void SetArray(JsonObject root,string path,IEnumerable<double> values){var p=Parent(root,path,out var leaf);p[leaf]=new JsonArray(values.Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray());}
}
