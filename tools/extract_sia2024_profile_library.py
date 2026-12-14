#!/usr/bin/env python3
import copy, hashlib, importlib.util, json, pathlib, sys

root=pathlib.Path(__file__).resolve().parents[1]
src=root/'reference'/'SIA2024'/'config_generate_sia_source.py'
corrections_path=root/'reference'/'SIA2024'/'profile_library_user_corrections_v1.json'
out=root/'src'/'IVANCALC.Eaw.BuildingIntegration'/'Resources'/'sia2024_user_code_profile_library_v4.json'

spec=importlib.util.spec_from_file_location('sia_profile_source',src)
mod=importlib.util.module_from_spec(spec); spec.loader.exec_module(mod)
provider=mod.ZoneDataProvider()

def clean(v):
    if hasattr(v,'tolist'): return v.tolist()
    if isinstance(v,dict): return {str(k):clean(x) for k,x in v.items()}
    if isinstance(v,(list,tuple)): return [clean(x) for x in v]
    if hasattr(v,'item'):
        try:return v.item()
        except Exception:pass
    return v


def prune_resolved_profile(value):
    value=clean(value)
    if not isinstance(value,dict): return value
    out={}
    for k,v in value.items():
        # Annual 8760 vectors are reproducible from 24 h schedules + calendar and are
        # deliberately not embedded in the GH resource. Keep scalar annual totals.
        if k.startswith('schedule_') and k.endswith('_annual'):
            continue
        out[k]=prune_resolved_profile(v) if isinstance(v,dict) else clean(v)
    return out

def get(d,*path,default=None):
    cur=d
    for p in path:
        if not isinstance(cur,dict) or p not in cur:return default
        cur=cur[p]
    return clean(cur)

profiles=[]
for idx,(name,cfg) in enumerate(mod.ZONES.items(),1):
    code=name.split(' ',1)[0]
    base=cfg['base']
    scenarios={}
    for scenario in ('Existing','Standard','Target'):
        # Preserve both the merged source inputs and the complete source-code-resolved profile.
        # V4 uses these snapshots to expose the full profile transparently and to reproduce
        # dependency recalculation in the canonical C# editor/runtime.
        zone_cfg=mod.ZONES[name]
        merged=copy.deepcopy(zone_cfg.get('base', {}))
        for key,value in zone_cfg.get('overrides', {}).get(scenario, {}).items():
            if isinstance(value,dict) and key in merged:
                merged[key].update(copy.deepcopy(value))
            else:
                merged[key]=copy.deepcopy(value)
        p=provider.get_zone_data_internal(name,scenario)
        scenarios[scenario]={
            'inputSnapshot':clean(merged),
            'fullResolved':prune_resolved_profile(p),
            'heatingSetpointC':get(p,'climate','design_temperature','heating_case'),
            'coolingSetpointC':get(p,'climate','design_temperature','cooling_case'),
            'occupancyAreaM2PerPerson':get(p,'people','area_per_person'),
            'occupancyDensityPerM2':get(p,'people','occupancy_density'),
            'activityMet':get(p,'people','activity_level'),
            'occupantsTotalGainWPerPerson':get(p,'people','total_heat_emission'),
            'occupantsSensibleGainWPerPersonHeating':get(p,'people','sensible_heat_emission','heating_case'),
            'occupantsSensibleGainWPerPersonCooling':get(p,'people','sensible_heat_emission','cooling_case'),
            'moistureProductionGPerPersonHHeating':get(p,'people','moisture_production_person','heating_case'),
            'moistureProductionGPerPersonHCooling':get(p,'people','moisture_production_person','cooling_case'),
            'co2EmissionLPerPersonH':get(p,'people','co2_emission'),
            'equipmentPowerWm2':get(p,'equipment','electrical_power_equipment'),
            'processPowerWm2':get(p,'equipment','process_systems_power'),
            'lightingReferencePowerWm2':get(p,'lighting','power_lighting'),
            'lightingTargetLux':get(p,'lighting','illuminance'),
            'lightingReferenceIlluminanceLux':get(p,'lighting','reference_illuminance'),
            'lightingPresenceType':get(p,'daylight','presence_type'),
            'lightingPresenceCorrection':get(p,'daylight','correction_factor_presence_control'),
            'lightingSimultaneityFactor':get(p,'daylight','simultaneity_factor'),
            'sourceTLightPresentHoursPerDay':get(p,'daylight','t_light_present'),
            'sourceTLight11HoursPerDay':get(p,'daylight','t_light_11'),
            'sourceTLightMinHoursPerDay':get(p,'daylight','t_light_min'),
            'sourceLighting24':get(p,'lighting','schedule_lighting'),
            'lightingUsageAvailability24':get(p,'lighting','usage_hours_total_profile'),
            'sourceLightingPower24Wm2':get(p,'lighting','schedule_lighting_power'),
            'visibleTransmittanceReference':get(p,'building_physics','light_transmission_factor'),
            'ventilationRateNonPersonM3hM2':get(p,'ventilation','ventilation_rate_non_person'),
            'processOutdoorAirM3hM2':get(p,'ventilation','process_related_outdoor_air_flow'),
            'sourceVentilation24':get(p,'ventilation','schedule_ventilation'),
            'sourceVentilationAir24M3hM2':get(p,'ventilation','schedule_ventilation_air'),
            'scenarioReference':{
                'uWindowWm2K':get(p,'building_physics','u_value_window'),
                'uOpaqueWm2K':get(p,'building_physics','u_value_opaque_components'),
                'gGlazing':get(p,'building_physics','g_value_glazing'),
                'gTotal':get(p,'building_physics','g_value_total'),
                'infiltrationReference':get(p,'ventilation','infiltration'),
                'fanPowerReference':get(p,'ventilation','fan_power'),
                'heatRecoveryEfficiencyReference':get(p,'ventilation','heat_recovery_efficiency'),
                'lampLuminousEfficacyLmW':get(p,'lighting','lamp_luminous_efficacy'),
            },
            'dhw':{
                'referenceUnit':get(p,'water','reference_unit'),
                'demandPerUnitLd':get(p,'water','dhw_demand_per_unit_l_d'),
                'unitsPerPerson':get(p,'water','units_per_person'),
                'waterToDhwRatio':get(p,'water','water_to_dhw_ratio'),
            }
        }
    profiles.append({
        'id':f'SIA2024:{code}', 'sourceName':name, 'code':code,
        'occupancy24':clean(get(base,'people','schedule_occupancy',default=[0.0]*24)),
        'equipment24':clean(get(base,'equipment','schedule_equipment',default=[0.0]*24)),
        'daysOffPerWeek':int(get(base,'calendar','days_off_per_week',default=0) or 0),
        'monthlySimultaneousProfile':clean(get(base,'calendar','monthly_simultaneous_profile',default=[1.0]*12)),
        'scenarios':scenarios,
    })

corrections=json.loads(corrections_path.read_text(encoding='utf-8'))
correction_by_name={c['targetName']:c for c in corrections.get('corrections',[]) if c.get('targetKind')=='BuildingTemplate'}
buildings=[]
applied=[]
for name,source_composition in mod.BUILDINGS.items():
    source_total=float(sum(float(v) for v in source_composition.values()))
    correction=correction_by_name.get(name)
    composition=correction.get('replacementComposition',source_composition) if correction else source_composition
    rows=[]
    for zone_name,pct in composition.items():
        if zone_name not in mod.ZONES:
            raise KeyError(f"Correction for {name} references unknown SIA zone '{zone_name}'.")
        code=zone_name.split(' ',1)[0]
        rows.append({'profileId':f'SIA2024:{code}','sourceName':zone_name,'floorAreaPercent':float(pct)})
    total=sum(x['floorAreaPercent'] for x in rows)
    correction_note=None
    if correction:
        correction_note=correction.get('reason')
        applied.append({'targetName':name,'sourceTotalPercent':source_total,'correctedTotalPercent':total,'reason':correction_note})
    buildings.append({'id':'SIA2024_BUILDING:'+name,'sourceName':name,'entries':rows,'totalPercent':total,'sourceTotalPercent':source_total,'correctionNote':correction_note})

source_sha=hashlib.sha256(src.read_bytes()).hexdigest()
correction_sha=hashlib.sha256(corrections_path.read_bytes()).hexdigest()
payload={
 'schema':'IVANCALC.SIA2024.UserCodeProfileLibrary.v4',
 'datasetId':'SIA2024_USER_CODE_PROFILE_LIBRARY_V4',
 'sourceStatus':'ExternalDependencyWithUserCorrections',
 'sourceSha256':source_sha,
 'correctionStatus':'UserProvidedCorrection',
 'correctionSha256':correction_sha,
 'correctionsApplied':applied,
 'profileCount':len(profiles),'buildingTemplateCount':len(buildings),
 'notes':[
   'User-supplied Python source preserved verbatim; dataset does not constitute verified normative SIA text.',
   'Scenario envelope/system values are reference metadata only and must not overwrite actual EAW construction/system ownership.',
   'Derived person/daylight quantities are source-code-derived and retain that provenance.',
   'PLE2 materializes calendar dates/month modifiers in C#; defective source annual 8760 generator is not imported.',
   'V4 preserves each scenario input snapshot and the complete source-code-resolved profile so the canonical editor can expose all available fields and reproduce dependency recalculation.',
   'V4 keeps explicit user correction overlays without altering the frozen Python source; each corrected building template retains its original source total and correction note.'
 ],
 'profiles':profiles,'buildingTemplates':buildings,
}
out.parent.mkdir(parents=True,exist_ok=True)
out.write_text(json.dumps(payload,ensure_ascii=False,separators=(',',':'),sort_keys=True),encoding='utf-8')
print(out)
print(hashlib.sha256(out.read_bytes()).hexdigest(), len(profiles),len(buildings))
