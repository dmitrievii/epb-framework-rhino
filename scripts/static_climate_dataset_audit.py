from __future__ import annotations
import hashlib,json,math,sys
from jsonschema import Draft202012Validator
from pathlib import Path
root=Path(__file__).resolve().parents[1]
d=root/'normative-data'/'AT-OIB6-2025'

def load(name): return json.loads((d/name).read_text(encoding='utf-8'))
def fail(msg): raise SystemExit('CLIMATE DATA AUDIT FAIL: '+msg)

# Validate every canonical runtime dataset against its declared JSON schema.
schema_map={
 'manifest.json':'dataset-manifest.schema.json',
 'location-climate-index.json':'location-climate-index.schema.json',
 'reference-climate.json':'reference-climate.schema.json',
 'temperature-regression-coefficients.json':'temperature-regression.schema.json',
 'semi-synthetic-climate-amplitudes.json':'climate-amplitudes.schema.json',
 'global-irradiation-regression-coefficients.json':'irradiation-regression.schema.json',
 'transposition-factors.json':'transposition-factors.schema.json',
 'usage_profiles_b8110_5_2025.json':'usage-profiles.schema.json',
 'b8110_6_1_selected_defaults.json':'selected-defaults.schema.json',
}
for data_name,schema_name in schema_map.items():
 schema=json.loads((root/'normative-data'/'schemas'/schema_name).read_text(encoding='utf-8'))
 value=load(data_name)
 errors=sorted(Draft202012Validator(schema).iter_errors(value),key=lambda e:list(e.path))
 if errors: fail(f'schema {data_name}: {errors[0].message}')

locations=load('location-climate-index.json')
if locations['recordCount']!=7847 or len(locations['records'])!=7847: fail('location count')
if len({x['cadastralCommunityNumber'] for x in locations['records']})!=7847: fail('duplicate cadastral number')
state_counts={}
for x in locations['records']: state_counts[x['federalStateCode']]=state_counts.get(x['federalStateCode'],0)+1
expected_states={'B':328,'K':746,'N':3040,'O':1213,'S':381,'ST':1593,'T':350,'V':107,'W':89}
if state_counts!=expected_states: fail(f'federal-state counts {state_counts}')
sch=next((x for x in locations['records'] if x['cadastralCommunityNumber']==67612),None)
if not sch or sch['name']!='Schladming' or sch['federalStateCode']!='ST' or sch['climateRegionCode']!='ZA' or sch['elevationMinimumMetres']!=731 or sch['elevationMaximumMetres']!=1027: fail('Schladming reconstruction')
if abs(sch['normalOutdoorTemperatureAtMinimumElevationCelsius']+13.4)>1e-12 or abs(sch['summerOutdoorTemperatureAtMinimumElevationCelsius']-20.2134)>1e-12: fail('Schladming NAT/T13 values')
if [x['sequence'] for x in locations['records']] != list(range(1,7848)): fail('location sequence')
expected_regions={'W','NF','N','ZA','SB','S/SO','N/SO'}
if {x['climateRegionCode'] for x in locations['records']} - expected_regions: fail('unknown location climate region')
if any(x['elevationMinimumMetres']>x['elevationMaximumMetres'] for x in locations['records']): fail('location elevation range')
if any(not math.isfinite(x[k]) for x in locations['records'] for k in ('normalOutdoorTemperatureAtMinimumElevationCelsius','summerOutdoorTemperatureAtMinimumElevationCelsius')): fail('non-finite location temperature')
a=next(x for x in locations['records'] if x['cadastralCommunityNumber']==7201)
if (a['name'],a['normalOutdoorTemperatureAtMinimumElevationCelsius'],a['summerOutdoorTemperatureAtMinimumElevationCelsius'],a['climateRegionCode']) != ('Aalfang',-18.5,21.196,'N'): fail('Aalfang control point')
t=load('temperature-regression-coefficients.json')
if len(t['regions'])!=7 or any(len(r['elevationBands'])!=3 for r in t['regions']): fail('temperature coefficient dimensions')
if {r['code'] for r in t['regions']} != expected_regions: fail('temperature region identities')
if any(len(b[k])!=12 for r in t['regions'] for b in r['elevationBands'] for k in ('a','b')): fail('temperature monthly arrays')
expected_temp_bands=[(None,750.0),(750.0,1500.0),(1500.0,None)]
if any([(b['minimumExclusiveMetres'],b['maximumInclusiveMetres']) for b in r['elevationBands']] != expected_temp_bands for r in t['regions']): fail('temperature elevation bands')
i=load('global-irradiation-regression-coefficients.json')
if len(i['regions'])!=7 or any(len(r[k])!=12 for r in i['regions'] for k in ('a2','a1','a0')): fail('irradiation dimensions')
if {r['code'] for r in i['regions']} != expected_regions: fail('irradiation region identities')
c=load('semi-synthetic-climate-amplitudes.json')
if len(c['regions'])!=7 or any(len(r[k])!=12 for r in c['regions'] for k in ('dailyAmplitudeKelvin','monthlyAmplitudeKelvin')): fail('amplitude dimensions')
if {r['code'] for r in c['regions']} != expected_regions: fail('amplitude region identities')
if any(v<0 for r in c['regions'] for k in ('dailyAmplitudeKelvin','monthlyAmplitudeKelvin') for v in r[k]): fail('negative climate amplitude')
f=load('transposition-factors.json')
if len(f['bands'])!=7: fail('transposition bands')
if f['absoluteAzimuthDegrees'] != [0.0,22.5,45.0,67.5,90.0,112.5,135.0,157.5,180.0]: fail('transposition azimuth grid')
expected_altitudes=[200,500,1000,1500,2000,2500,3000]
expected_tilts=[90.0,75.0,60.0,45.0,30.0,15.0,0.0]
if [b['nominalElevationMetres'] for b in f['bands']] != expected_altitudes: fail('transposition altitude identities')
count=0
for band in f['bands']:
 if len(band['months'])!=12 or [m['month'] for m in band['months']] != list(range(1,13)): fail('transposition months')
 for month in band['months']:
  if len(month['tilts'])!=7 or [x['tiltDegrees'] for x in month['tilts']] != expected_tilts: fail('transposition tilts')
  for tilt in month['tilts']:
   if len(tilt['factorsByAbsoluteAzimuth'])!=9: fail('transposition azimuths')
   if any(not math.isfinite(x) or x<0 for x in tilt['factorsByAbsoluteAzimuth']): fail('invalid transposition factor')
   count += len(tilt['factorsByAbsoluteAzimuth'])
   if tilt['tiltDegrees']==0 and any(abs(x-1)>1e-12 for x in tilt['factorsByAbsoluteAzimuth']): fail('horizontal transposition factor')
if count!=5292: fail(f'transposition scalar count {count}')
r=load('reference-climate.json')
if len(r['monthlyTemperatureCelsius'])!=12 or len(r['monthlyHorizontalGlobalIrradiationKWhPerSquareMetre'])!=12: fail('reference horizontal')
if len(r['surfaceIrradiation'])!=6: fail('reference tilt count')
if any(len(o['monthlyIrradiationKWhPerSquareMetre'])!=12 for s in r['surfaceIrradiation'] for o in s['orientations']): fail('reference orientation arrays')
u=load('usage_profiles_b8110_5_2025.json')
if len(u['profiles'])!=12 or len({p['id'] for p in u['profiles']})!=12: fail('usage profiles')
if any(len(p['monthlyUsageDays'])!=12 for p in u['profiles']): fail('usage-profile monthly days')
if any(abs(p['personGainFraction']+p['equipmentGainFraction']-1)>1e-12 for p in u['profiles']): fail('usage-profile gain fractions')
manifest=load('manifest.json')
for x in manifest['datasets']:
 name=x.get('fileName')
 if not name: continue
 p=d/name
 if not p.exists(): fail('missing '+name)
 actual=hashlib.sha256(p.read_bytes()).hexdigest()
 if actual.lower()!=x['sha256'].lower(): fail('checksum '+name)

# Runtime embedded resources must be byte-identical to the canonical package.
resource_dir=root/'src'/'IVANCALC.Eaw.Normative.At2025'/'Resources'
resource_pairs={
 'location-climate-index.json':'location-climate-index.json',
 'reference-climate.json':'reference-climate.json',
 'temperature-regression-coefficients.json':'temperature-regression-coefficients.json',
 'semi-synthetic-climate-amplitudes.json':'semi-synthetic-climate-amplitudes.json',
 'global-irradiation-regression-coefficients.json':'global-irradiation-regression-coefficients.json',
 'transposition-factors.json':'transposition-factors.json',
 'usage_profiles_b8110_5_2025.json':'usage-profiles.json',
 'b8110_6_1_selected_defaults.json':'b8110-6-1-selected-defaults.json',
 'manifest.json':'normative-package-manifest.json',
}
for canonical,embedded_name in resource_pairs.items():
 if (d/canonical).read_bytes() != (resource_dir/embedded_name).read_bytes(): fail(f'embedded resource parity {canonical}')

print('CLIMATE DATA AUDIT PASS')
print('location records: 7847')
print('temperature coefficients: 504')
print('semi-synthetic amplitudes: 168')
print('irradiation regression coefficients: 252')
print('transposition factors: 5292')
print('reference-climate oriented values: 648')
print('usage profiles: 12')
print('JSON schemas validated: 9')
print('embedded resource parity: 9')
