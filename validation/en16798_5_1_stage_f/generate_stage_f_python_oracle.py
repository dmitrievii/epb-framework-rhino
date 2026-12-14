"""Independent v0.30 vectors for Stage F operations. Re-run from embedded package.
Usage: python generate_stage_f_python_oracle.py <parent of standard_package> <output.json>
"""
import sys,random,json,math
sys.path.insert(0,sys.argv[1]+'/standard_package')
from standard_core import heat_recovery as hr,recirculation as rc,coils,humidification as hu,fans,airflow
r=random.Random(167985121)
rows=[]
def add(k,func,*vals):
    ret=float(func(*vals))
    assert math.isfinite(ret)
    rows.append({'key':k,'args':[float(v) for v in vals],'expected':ret})
for i in range(24):
    oda=r.uniform(-10,36); ext=r.uniform(17,29); eta=r.uniform(.1,.9)
    frost=r.uniform(-10,10); lim=r.uniform(10,30); desired=r.uniform(16,23)
    odaX=r.uniform(.003,.012); extX=r.uniform(.004,.015); eX=r.uniform(.0,.9)
    f=r.uniform(.3,1); x1=r.uniform(.004,.009); x2=r.uniform(.006,.014)
    add('HR39a',hr.heat_recovery_supply_temperature_uncontrolled_c,oda,eta,ext)
    add('HR39b',hr.heat_recovery_supply_temperature_heating_limited_c,lim,oda,eta,ext,frost)
    add('HR39c',hr.heat_recovery_supply_temperature_cooling_limited_c,desired,oda,eta,ext,frost)
    add('HR39d',hr.heat_recovery_supply_temperature_otherwise_c,frost)
    add('HR_X',hr.supply_air_humidity_ratio_after_heat_recovery_kg_per_kg_dry_air,odaX,eX,extX)
    add('ROTARY_X',hr.moisture_recovery_effectiveness_rotary,*[r.uniform(.1,.85) for j in range(5)])
    add('OTHER_X',hr.moisture_recovery_effectiveness_other,r.uniform(.1,.8),r.uniform(.3,1.1))
    qz=[r.uniform(20,300) for _ in range(3)]; qs=[q+r.uniform(50,300) for q in qz]
    # List-flow methods use numeric arguments expanded via dedicated C# switch.
    add('MIN_VAR',rc.minimum_outdoor_air_fraction_variable,f,qz,qs) if False else None
    rows.append({'key':'MIN_VAR','args':[f,*qz,*qs], 'expected':float(rc.minimum_outdoor_air_fraction_variable(f,qz,qs))})
    rows.append({'key':'MIN_FIXED','args':[f,*qz,800.], 'expected':float(rc.minimum_outdoor_air_fraction_fixed(f,qz,800.))})
    rec=r.uniform(5,34); mix=rc.supply_air_temperature_after_recirculation_uncontrolled_c(f,ext,rec)
    add('MIX_T',rc.supply_air_temperature_after_recirculation_uncontrolled_c,f,ext,rec)
    add('MIX_X',rc.supply_air_humidity_ratio_after_recirculation_kg_per_kg_dry_air,f,extX,odaX)
    add('CURRENT_F',rc.current_outdoor_air_fraction,f,f,mix,ext,rec)
    add('COOL_TARGET',coils.required_supply_temperature_after_cooling_controlled_c,r.uniform(10,20),r.uniform(12,25),r.uniform(15,29))
    add('COOL_X',coils.required_supply_humidity_ratio_after_cooling_kg_per_kg_dry_air,r.uniform(.004,.011),r.uniform(.006,.013),r.uniform(.004,.012))
    add('HUM_X',hu.supply_air_humidity_ratio_after_humidifier_kg_per_kg_dry_air,x2,x1)
    add('HUM_DT',hu.humidifier_supply_temperature_change_nonsteam_k,r.uniform(.6,.7),r.uniform(.00027,.0003),x2,x1)
    add('FAN_DT',fans.fan_temperature_rise_k,r.uniform(100,900),r.uniform(0,1),r.uniform(1.1,1.3),r.uniform(.00027,.0003),r.uniform(.4,.9))
    add('HEAT_T',coils.actual_supply_temperature_after_heating_c,r.uniform(8,19),r.uniform(0,3),r.uniform(300,1500),r.uniform(1.1,1.3),r.uniform(.00027,.0003),r.uniform(0,1))
    add('VARIABLE_Q',airflow.supply_airflow_variable_m3_h,r.uniform(.3,1),r.uniform(.1,.6),r.uniform(700,1500),r.uniform(100,1100))
with open(sys.argv[2],'w') as f: json.dump(rows,f,indent=1)
print(len(rows),'v0.30 independent Python comparisons covering',len(set(r['key'] for r in rows)),'operations')
