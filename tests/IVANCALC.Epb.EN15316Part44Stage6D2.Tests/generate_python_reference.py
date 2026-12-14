"""Generate parity fixtures with the unmodified user Python v0.9 EN15316-4-4 source.
Reference path explicitly supplied as argument; not required for normal C# tests.
"""
import csv
import sys
from pathlib import Path
sys.path.insert(0,str(Path(sys.argv[1]).resolve()))
from standard_core.load_profile import LoadProfileProductData, LoadProfileStepInput, calculate_load_profile_step
out=Path(__file__).with_name('python_v09_reference.csv')
rows=[]
for negative in (0,1):
 for location in ('INT','EXT'):
  for aux in ('interpolated_auxiliary_power','standby_only_when_only_net_power_known'):
   for t in (1.0, 2.0):
    for q in (0.,1.,4.,8.,12.,16.,20.):
     p=LoadProfileProductData('CEG','H','NG',1,
       20.,4.1,.7,1.05 if negative else .91,.70 if negative else .71,.35 if negative else .20,
       12.,4.,.4,1.1 if negative else .88,.70 if negative else .56,.40 if negative else .32,
       2.,.2,0.,.1,0.)
     v=calculate_load_profile_step(LoadProfileStepInput(
       p,q*t,'TEST:M10-8',t,location,'HEX',0.,'PRODUCT:STANDBY', 'PRODUCT:EN50465',aux, standby_duration_h=t))
     rows.append([negative,location,0 if aux=='interpolated_auxiliary_power' else 1,int(t),q,
         v.thermal_power_output_kw, v.electrical_power_output_kw, v.electrical_energy_output_kwh,
         v.auxiliary_power_kw if v.auxiliary_power_kw is not None else 'NULL',
         v.auxiliary_energy_kwh, v.generation_heat_loss_kw, v.generation_heat_loss_kwh,
         v.recoverable_heat_loss_kwh,v.generation_input_power_kw, v.generation_input_energy_kwh,
         v.electrical_efficiency if v.electrical_efficiency is not None else 'NULL',
         v.thermal_efficiency if v.thermal_efficiency is not None else 'NULL',
         v.equivalent_full_load_time_h,
         v.expenditure_value if v.expenditure_value is not None else 'NULL',
         v.power_to_heat_ratio if v.power_to_heat_ratio is not None else 'NULL',
         v.heat_loss_test_points_algebraic_kw['chp100_sup0'],
         v.heat_loss_test_points_algebraic_kw['chp100_sup100']])
with out.open('w',newline='') as f:
 writer=csv.writer(f);writer.writerows(rows)
print('Python v0.9 reference cases:',len(rows), '=>',out)
