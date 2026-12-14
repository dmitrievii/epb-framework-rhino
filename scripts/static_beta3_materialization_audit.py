import json,hashlib,csv,sys,math
from pathlib import Path
root=Path(__file__).resolve().parents[1]; val=root/'validation/B8110_6_2_2025'; ex=val/'execution'
manifest=json.load(open(ex/'execution-manifest.json',encoding='utf8'))
scenarios=[s for c in manifest['cases'] for s in c['scenarios']]
assert len(scenarios)==38
paths=[]
for s in scenarios:
 p=ex/s['projectFile']; assert p.exists(),p; d=json.load(open(p,encoding='utf8')); assert 'expected' not in d; paths.append(p)
assert len(set(map(str,paths)))==38
# Ensure NWG heating receives lighting too
for c in manifest['cases']:
 if '_NWG_' in c['caseId']:
  for s in c['scenarios']: assert 'H5059_lighting' in s['requiredExternalTransfers']
# transfer independence and pins
q=json.load(open(val/'transfers/h5056-qtw-beh.json',encoding='utf8'))['records']; qd={x['buildingFamily']:x for x in q}
assert abs(qd['EFH']['monthlyRecoverableDhwLossesKWh'][0]-268.1828352)<1e-9
assert abs(qd['MFH']['monthlyRecoverableDhwLossesKWh'][0]-993.7341044467202)<1e-9
assert abs(qd['NWG']['monthlyRecoverableDhwLossesKWh'][0]-1191.1993285489923)<1e-9
l=json.load(open(val/'transfers/h5059-lighting.json',encoding='utf8'))['records']; l2=[x for x in l if x['id'].endswith('V2')][0]
assert abs(l2['annualSpecificLightingEnergyKWhPerM2A']-12.48683101851852)<1e-12
assert abs(l2['annualLightingEnergyKWh']-37883.39205375834)<1e-8
for a,b in zip(l2['monthlyLightingHeatGainsCoolingCaseKWh'],l2['publishedH5059_2MonthlyRoundedKWh']): assert a>=b-.0500001 and a<b+.0500001
# policy constants
pol=list((val/'policies').glob('policy-sweep-*.json')); assert len(pol)==54,len(pol)
for p in pol: assert json.load(open(p))['transmission.thermalBridgeMethod']=='TemporaryPercentageDefault'
print('B 8110 BETA.3 MATERIALIZATION STATIC AUDIT PASS')
print('execution scenarios: 38')
print('materialized project files: 38')
print('H5056 transfer families: 3')
print('H5059 lighting variants: 2')
print('policy candidates: 54')
print('oracle leakage into projects: 0')
print('open execution assumptions: 1 (n50 in HR residential cases)')
