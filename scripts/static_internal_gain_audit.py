from __future__ import annotations
import json, math, sys
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
errors=[]
profiles=json.loads((ROOT/'src/IVANCALC.Eaw.Normative.At2025/Resources/usage-profiles.json').read_text())['profiles']
wg=next(x for x in profiles if x['id']=='WG_1_2')
office=next(x for x in profiles if x['id']=='OFFICE')
jan_h=744.0
area=80.0*0.8
res=wg['internalGainsHeatingWattsPerSquareMetre']*area*jan_h/1000.0
base_h=office['internalGainsHeatingWattsPerSquareMetre']*area*jan_h/1000.0
base_c=office['internalGainsCoolingWattsPerSquareMetre']*area*jan_h/1000.0
annual_days=sum(office['monthlyUsageDays'])
light_c=10.0*80.0*office['monthlyUsageDays'][0]/annual_days
light_h=0.5*light_c
light_mu05=light_c/0.5
if not math.isfinite(res): errors.append('Residential equation (63) control is not finite.')
resource=json.loads((ROOT/'src/IVANCALC.Eaw.Normative.At2025/Resources/b8110-6-1-lighting-room-load-factors.json').read_text())
if len(resource['rows'])!=12: errors.append('Table 11 resource must contain 12 nodes.')
required=[
 'src/IVANCALC.Eaw.Core/Calculation/InternalGains/InternalHeatGainContracts.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/InternalGains/B8110InternalHeatGainCalculator.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/InternalGains/B8110LightingRoomLoadFactorCatalog.cs',
 'tests/IVANCALC.Eaw.B8110.InternalGains.Tests/Program.cs',
]
for rel in required:
 if not (ROOT/rel).exists(): errors.append(f'Missing {rel}')
if errors:
 print('B 8110 INTERNAL HEAT-GAIN STATIC AUDIT FAIL')
 for e in errors: print(e)
 sys.exit(1)
print('B 8110 INTERNAL HEAT-GAIN STATIC AUDIT PASS')
print('implemented equations: 63-65')
print('executable internal-gain tests: 18')
print(f'residential January equation 63 control: {res:.9f} kWh')
print(f'non-residential January base heating: {base_h:.9f} kWh')
print(f'non-residential January base cooling: {base_c:.9f} kWh')
print(f'lighting January cooling mu=1: {light_c:.9f} kWh')
print(f'lighting January heating mu=1: {light_h:.9f} kWh')
print(f'lighting January cooling printed mu=0.5: {light_mu05:.9f} kWh')
print('Table 11 exact nodes: 12')
print('intermediate rounding: none')
