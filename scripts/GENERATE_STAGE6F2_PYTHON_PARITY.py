#!/usr/bin/env python3
"""Rebuild reproducible independent Python v1.1 expected-output fixtures.
Usage: python GENERATE_STAGE6F2_PYTHON_PARITY.py /path/to/extracted/standard_package <output.json>
The original Python package must be the original v1.1 SHA-256 source, not C# translated algorithms.
"""
import sys, json, random, dataclasses
from pathlib import Path
sys.path.insert(0, sys.argv[1]); from standard_core.solvers import OnOffHeaterInput,calculate_onoff_heater
from standard_core.high_low_modulating import HighLowModulatingHeaterInput, calculate_high_low_modulating_heater
from standard_core.water_connection import WaterConnectedStoveInput,calculate_water_connected_stove
r=random.Random(20261031)
root=Path(sys.argv[1]); examples=root/'examples'; cases=[]; n_rejected={}
config=[('onoff','minimal_case_example.json','onoff_heater',OnOffHeaterInput,calculate_onoff_heater),('modulating','modulating_case_example.json','high_low_modulating_heater',HighLowModulatingHeaterInput,calculate_high_low_modulating_heater),('water','water_connected_stove_case_example.json','water_connected_stove',WaterConnectedStoveInput,calculate_water_connected_stove)]
def add(mode,p,cls,fn,name):
    try:
        out=dataclasses.asdict(fn(cls(**p)))
    except (ValueError,ZeroDivisionError,OverflowError) as exc:
        n_rejected[mode]=n_rejected.get(mode,0)+1
        return False
    cases.append(dict(id=name,method=mode,input=p,expected=out))
    return True
for mode,filename,key,cls,fn in config:
    base=json.loads((examples/filename).read_text())[key]
    add(mode,base,cls,fn,mode+'_canonical')
    zero=dict(base)
    zero['generator_operation_time_h']=0.
    zero['required_air_heat_output_kwh' if mode=='water' else 'required_heat_output_kwh']=0.
    add(mode,zero,cls,fn,mode+'_off')
    for i in range(250):
        p=dict(base)
        t=r.choice([1.,2.,4.,24.,168.]); p['generator_operation_time_h']=t
        full=r.uniform(4.,35.); p['max_iteration_count']=100
        if mode=='onoff':
            p['full_load_thermal_input_kw']=full
            p['required_heat_output_kwh']=full*t*r.uniform(.09,1.12)
            p['chimney_loss_on_pct']=r.uniform(1,18);p['combustion_efficiency_net_pct']=r.uniform(85,105)
        elif mode=='modulating':
            p['full_load_thermal_input_kw']=full
            p['minimum_thermal_input_kw']=full*r.uniform(.15,.62)
            p['required_heat_output_kwh']=full*t*r.uniform(.08,1.12)
            p['chimney_loss_on_full_pct']=r.uniform(0,15);p['chimney_loss_on_min_pct']=r.uniform(0,20)
            p['combustion_efficiency_full_net_pct']=r.uniform(88,103)
            p['combustion_efficiency_min_net_pct']=r.uniform(88,106)
            p['control_type']=r.choice(['high_low','modulating'])
            for field in ['burner_aux_power_full_kw','blower_aux_power_full_kw','burner_aux_power_min_kw','blower_aux_power_min_kw']:
                p[field]=r.uniform(0,.06)
        else:
            p['rated_air_output_kw']=r.uniform(3,18)
            p['rated_water_output_kw']=r.uniform(.5,10)
            p['combustion_efficiency_net_pct']=r.uniform(62,98)
            p['required_air_heat_output_kwh']=p['rated_air_output_kw']*t*r.uniform(.08,1.30)
            p['automatic_feed_control']=r.choice([True,False])
        p['generator_air_temperature_c']=r.uniform(15,28)
        p['test_air_temperature_c']=r.uniform(12,25)
        p['temperature_correction_factor_pct_per_k']=r.uniform(0,.08)
        p['load_factor_exponent']=r.uniform(0,1)
        p['ventilation_loss_on_pct']=r.uniform(0,2)
        p['ventilation_loss_off_pct']=r.uniform(0,1)
        p['pilot_loss_pct']=r.uniform(0,.5)
        p['auxiliary_energy_recovery_factor']=r.uniform(0,.8)
        if mode!='water':
            p['envelope_loss_pct']=r.uniform(0,3)
            p['envelope_loss_correction_factor']=r.uniform(0,1)
        for field in ['burner_aux_power_kw','blower_aux_power_kw','standby_aux_power_kw']:
            if field in p:p[field]=r.uniform(0,.06)
        add(mode,p,cls,fn,f'{mode}_{i:03}')
    # Rejecting known invalid inputs must not be mistaken for a valid zero output.
    for field,bad in [('generator_operation_time_h',-1),('auxiliary_energy_recovery_factor',1.3),('max_iteration_count',0)]:
        p=dict(base);p[field]=bad
        try: fn(cls(**p))
        except (ValueError,ZeroDivisionError,OverflowError):cases.append(dict(id=f'{mode}_negative_{field}',method=mode,input=p,expected_error=True))
        else:raise AssertionError(f'Python accepted invalid {mode} {field}')
    p=dict(base);p['required_air_heat_output_kwh' if mode=='water' else 'required_heat_output_kwh']=-1
    try: fn(cls(**p))
    except (ValueError,ZeroDivisionError,OverflowError):cases.append(dict(id=f'{mode}_negative_demand',method=mode,input=p,expected_error=True))
    else:raise AssertionError('Python accepted negative demand')
meta={'python_reference':'EN15316-4-8 2017 standard_package v1.1', 'seed':20261031,'sample_count':len(cases),'python_rejected_random_draws':n_rejected}
Path(sys.argv[2]).write_text(json.dumps({'metadata':meta,'cases':cases},separators=(',',':'))+'\n')
print(meta)
