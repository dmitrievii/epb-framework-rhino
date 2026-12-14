from __future__ import annotations
import json, hashlib, math, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
FIX = ROOT / 'validation' / 'B8110_6_2_2025'
manifest = json.loads((FIX/'manifest.json').read_text(encoding='utf-8'))
errors=[]
case_ids=manifest['caseIds']
if manifest['fixtureCount'] != 8 or len(case_ids)!=8 or len(set(case_ids))!=8:
    errors.append('fixture count/case id uniqueness failure')

heating_vectors=cooling_vectors=external_vectors=0
monthly_values=annual_values=0
seen=set()
for entry in manifest['files']:
    p=FIX/entry['file']
    if not p.exists():
        errors.append(f'missing {p.name}'); continue
    digest=hashlib.sha256(p.read_bytes()).hexdigest()
    if digest != entry['sha256']:
        errors.append(f'hash mismatch {p.name}')
    d=json.loads(p.read_text(encoding='utf-8'))
    cid=d['caseId']
    seen.add(cid)
    hs=d['expected']['heatingCases']
    if len(hs)!=4 or [h['caseNumber'] for h in hs] != [1,2,3,4]:
        errors.append(f'{cid}: heating case numbering')
    area=d['inputContract']['conditionedGrossFloorAreaSquareMetres']
    volume=d['inputContract']['conditionedGrossVolumeCubicMetres']
    for h in hs:
        v=h['monthlyHeatingDemandKWh']
        if len(v)!=12 or any((not math.isfinite(x) or x<0) for x in v): errors.append(f'{cid}/H{h["caseNumber"]}: monthly vector')
        if abs(sum(v)/area-h['annualSpecificHeatingDemandKWhPerM2A']) > 0.011:
            errors.append(f'{cid}/H{h["caseNumber"]}: annual closure outside rounded-source allowance')
        heating_vectors += 1; monthly_values += 12; annual_values += 1
    c=d['expected'].get('coolingDemand')
    if c:
        v=c['monthlyCoolingDemandKWh']
        if len(v)!=12 or any((not math.isfinite(x) or x<0) for x in v): errors.append(f'{cid}/cooling: monthly vector')
        if abs(sum(v)/area-c['annualSpecificCoolingDemandKWhPerM2A']) > 0.011: errors.append(f'{cid}/cooling: annual closure')
        cooling_vectors += 1; monthly_values += 12; annual_values += 1
    ec=d['expected'].get('externalCoolingDemand',[])
    if ec:
        bases={x['climateBasis'] for x in ec}
        if bases != {'Reference','Site'}: errors.append(f'{cid}/external: climate coverage')
    for e in ec:
        v=e['monthlyExternalCoolingDemandKWh']
        if len(v)!=12 or any((not math.isfinite(x) or x<0) for x in v): errors.append(f'{cid}/external/{e["climateBasis"]}: monthly vector')
        if abs(sum(v)/volume-e['annualSpecificExternalCoolingDemandKWhPerM3A']) > 0.011: errors.append(f'{cid}/external/{e["climateBasis"]}: annual closure')
        external_vectors += 1; monthly_values += 12; annual_values += 1

if seen != set(case_ids): errors.append('manifest/case file mismatch')
if (heating_vectors,cooling_vectors,external_vectors,monthly_values,annual_values)!=(32,2,4,456,38):
    errors.append(f'coverage mismatch {(heating_vectors,cooling_vectors,external_vectors,monthly_values,annual_values)}')

# Strong cross-case invariants explicitly visible in the validation tables.
def load(cid): return json.loads((FIX/f'{cid}.json').read_text(encoding='utf-8'))
def hv(cid,n): return load(cid)['expected']['heatingCases'][n-1]['monthlyHeatingDemandKWh']
if hv('B8110_6_2_EFH_V1',1) != hv('B8110_6_2_EFH_V1',2): errors.append('EFH V1 case 1/2 invariant')
if hv('B8110_6_2_MFH_V1',1) != hv('B8110_6_2_MFH_V1',2): errors.append('MFH V1 case 1/2 invariant')
ref = hv('B8110_6_2_MFH_V2_1',2)
for cid in ['B8110_6_2_MFH_V2_2','B8110_6_2_MFH_V2_3']:
    if hv(cid,2) != ref: errors.append(f'{cid} reference-equipment invariant')

if errors:
    print('B 8110-6-2 FIXTURE AUDIT FAIL')
    for e in errors: print(' -',e)
    sys.exit(1)
print('B 8110-6-2 FIXTURE AUDIT PASS')
print('fixtures: 8')
print('heating monthly vectors: 32')
print('cooling monthly vectors: 2')
print('external cooling monthly vectors: 4')
print('monthly displayed oracle values: 456')
print('annual specific indicators: 38')
