"""Generate independent C# test vectors from supplied EN16798-5-1 v0.30 Python package.
Usage: python generate_python_oracle.py path/to/standard_package output.json
"""
import json,random,sys,os
sys.path.insert(0,sys.argv[1])
from standard_core import fans,energy,auxiliary
r=random.Random(1679851)
rows=[]
def add(eq, f, args):
    v=float(f(*args))
    rows.append({'equation':eq,'args':[float(x) for x in args],'expected':v})
for _ in range(24):
    rho=r.uniform(1.05,1.29); cp=r.uniform(.000275,.00029)
    q=r.uniform(20,1500); qe=r.uniform(20,1700)
    hours=r.uniform(.1,1.0)
    pa=r.uniform(80,1100); pae=r.uniform(80,950)
    eta=r.uniform(.3,.85); etae=r.uniform(.3,.85)
    x0=r.uniform(.004,.015); x1=r.uniform(.003,.010)
    tin=r.uniform(12,38); tout=r.uniform(4,26)
    add('72',fans.fan_electric_energy_kwh,(q,qe,pa,pae,eta,etae,hours))
    add('73',fans.fan_efficiency_current_interval,(eta,r.uniform(.5,1.0)))
    add('76',energy.ground_preheat_precool_energy_kwh,(rho,cp,q,r.uniform(.3,1.0),tin,tout,hours))
    add('78',energy.required_heating_energy_without_heat_recovery_kwh,(rho,cp,q,tin,r.uniform(-2,2),tout,hours))
    add('79',energy.recirculation_transferred_energy_kwh,(rho,cp,qe,r.uniform(.1,.9),tin,tout,hours))
    add('80',energy.required_cooling_coil_removed_energy_kwh,(rho,cp,q,tin,tout,r.uniform(.65,.7),x0,x1,hours))
    add('83',energy.humidification_water_demand_kg,(q,rho,x0,x1,hours))
    add('84',energy.required_heating_coil_energy_kwh,(rho,cp,q,tin,r.uniform(-2,2),tout,hours))
    add('87',auxiliary.ventilation_auxiliary_energy_total_kwh,(r.uniform(0,1),r.uniform(0,1),r.uniform(0,1)))
with open(sys.argv[2],'w',encoding='utf-8') as h:json.dump(rows,h,indent=1)
print(len(rows), 'independent Python oracle vectors')
