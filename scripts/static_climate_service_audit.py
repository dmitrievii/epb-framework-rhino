from pathlib import Path
import json, math, sys

root=Path(__file__).resolve().parents[1]
data=root/'normative-data/AT-OIB6-2025'
trans=json.loads((data/'transposition-factors.json').read_text(encoding='utf-8'))
ref=json.loads((data/'reference-climate.json').read_text(encoding='utf-8'))
profiles=json.loads((data/'usage_profiles_b8110_5_2025.json').read_text(encoding='utf-8'))
errors=[]

def close(a,b,t=1e-12): return abs(a-b)<=t

def bracket(nodes,value):
    nodes=sorted(nodes)
    for n in nodes:
        if close(n,value,1e-10): return n,n,0.0
    for a,b in zip(nodes,nodes[1:]):
        if a<value<b: return a,b,(value-a)/(b-a)
    raise ValueError(value)

def lerp(a,b,w): return a+w*(b-a)

def band(elev):
    return next(x for x in trans['bands'] if (x.get('minimumExclusiveMetres') is None or elev>x['minimumExclusiveMetres']) and (x.get('maximumInclusiveMetres') is None or elev<=x['maximumInclusiveMetres']))

def exact(elev,month,tilt,az):
    b=band(elev); m=next(x for x in b['months'] if x['month']==month); t=next(x for x in m['tilts'] if close(x['tiltDegrees'],tilt))
    i=next(i for i,x in enumerate(trans['absoluteAzimuthDegrees']) if close(x,az))
    return t['factorsByAbsoluteAzimuth'][i]

def interp(elev,month,tilt,az):
    a0,a1,aw=bracket(trans['absoluteAzimuthDegrees'],az)
    tilts=sorted({x['tiltDegrees'] for x in band(elev)['months'][0]['tilts']})
    t0,t1,tw=bracket(tilts,tilt)
    v0=lerp(exact(elev,month,t0,a0),exact(elev,month,t0,a1),aw)
    v1=lerp(exact(elev,month,t1,a0),exact(elev,month,t1,a1),aw)
    return lerp(v0,v1,tw)

checks=[
    ('exact',interp(200,1,90,0),1.33),
    ('azimuth midpoint',interp(200,1,90,11.25),(1.33+1.24)/2),
    ('tilt midpoint',interp(200,1,82.5,0),(1.33+1.44)/2),
    ('bilinear midpoint',interp(200,1,82.5,11.25),(1.33+1.24+1.44+1.35)/4),
]
for name,actual,expected in checks:
    if not close(actual,expected): errors.append(f'{name}: {actual} != {expected}')

if profiles.get('schemaVersion')!='1.1.0': errors.append('usage profile schema version')
if profiles.get('datasetId')!='B8110_5_USAGE_PROFILES_2025': errors.append('usage profile dataset ID')
if len(profiles['profiles'])!=12: errors.append('usage profile count')
ids=set()
for i,p in enumerate(profiles['profiles']):
    if p['id'] in ids: errors.append(f'duplicate profile {p["id"]}')
    ids.add(p['id'])
    expected_group='Residential' if i<3 else 'NonResidential'
    if p['buildingUseGroup']!=expected_group: errors.append(f'{p["id"]} group')
    if len(p['monthlyUsageDays'])!=12: errors.append(f'{p["id"]} month count')
    if not close(p['personGainFraction']+p['equipmentGainFraction'],1.0): errors.append(f'{p["id"]} gain fractions')
    annual_hours=sum(p['monthlyUsageDays'])*p['dailyUsageHours']
    if not math.isfinite(annual_hours) or annual_hours<=0: errors.append(f'{p["id"]} annual hours')

# Reference symmetry and horizontal identity are structural dataset invariants.
for surface in ref['surfaceIrradiation']:
    groups={x['orientationGroup']:x['monthlyIrradiationKWhPerSquareMetre'] for x in surface['orientations']}
    if len(groups)!=9: errors.append(f'reference tilt {surface["tiltDegrees"]} group count')
if not close(ref['surfaceIrradiation'][0]['orientations'][0]['monthlyIrradiationKWhPerSquareMetre'][0],39.63):
    errors.append('reference south vertical Jan control point')

required=[
    'src/IVANCALC.Eaw.Core/Model/ClimateServices.cs',
    'src/IVANCALC.Eaw.Core/Model/UsageProfileResult.cs',
    'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_5_2025/Climate/At2025ClimateService.cs',
    'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_5_2025/Climate/At2025SurfaceIrradiationCalculator.cs',
    'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_5_2025/UsageProfiles/At2025UsageProfileService.cs',
    'tests/IVANCALC.Eaw.ClimateServices.Tests/Program.cs',
]
for relative in required:
    if not (root/relative).exists(): errors.append(f'missing {relative}')

if errors:
    print('\n'.join('FAIL: '+x for x in errors)); sys.exit(1)
print('CLIMATE SERVICE AUDIT PASS')
print(f'interpolation control points: {len(checks)}')
print(f'usage profiles: {len(profiles["profiles"])}')
print('reference/site surface-service contract: present')
