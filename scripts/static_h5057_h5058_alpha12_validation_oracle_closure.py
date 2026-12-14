#!/usr/bin/env python3
from pathlib import Path
import json,sys
ROOT=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,ok,detail=''):
    checks.append((name,bool(ok),detail)); print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+str(detail)) if detail else ''))
def load(rel): return json.loads((ROOT/rel).read_text(encoding='utf-8'))
h57=load('validation/H5057_2_2025/h5057-2-alpha12-targets.json')
h58=load('validation/H5058_2_2025/h5058-2-alpha12-targets.json')
a57=load('validation/H5057_2_2025/h5057-2-alpha12-acceptance.json')
a58=load('validation/H5058_2_2025/h5058-2-alpha12-acceptance.json')
ck('H5057 target release alpha.12',h57.get('release')=='v0.6.0-alpha.12')
ck('H5058 target release alpha.12',h58.get('release')=='v0.6.0-alpha.12')
ck('H5057 identities 4/4',len(h57.get('variants',[]))==4 and all(v.get('inputIdentityClosed') for v in h57['variants']))
ck('H5058 identities 4/4',len(h58.get('variants',[]))==4 and all(v.get('inputIdentityClosed') for v in h58['variants']))

def count(doc,key): return sum(doc_v.get(key,{}).get(c) is not None for doc_v in doc['variants'] for c in ('reference','site'))
ck('H5057 exact validation oracle 8/8',count(h57,'targets')==8,count(h57,'targets'))
ck('H5058 exact final validation oracle 8/8',count(h58,'finalTargets')==8,count(h58,'finalTargets'))
# Shape and nonnegative checks.
for doc,key,fields in [(h57,'targets',['QhStar','Qc','QLFh','QLFc','QHrlt','QCrlt','QStrlt']),
                       (h58,'finalTargets',['QKKM','QRejection','QStaticPump','QRltPump','QRoomFan','QLFc','QKEB'])]:
  for v in doc['variants']:
    for c in ('reference','site'):
      t=v[key][c]
      ck(f'{v["id"]} {c} target present',t is not None)
      if t is None: continue
      for f in fields:
        a=t.get(f); ck(f'{v["id"]} {c} {f} shape',isinstance(a,list) and len(a)==12)
        if isinstance(a,list): ck(f'{v["id"]} {c} {f} nonnegative',all(isinstance(x,(int,float)) and x>=0 for x in a))
# H5058 displayed-row identity, tolerant only to 2-decimal table rounding.
for v in h58['variants']:
  for c in ('reference','site'):
    t=v['finalTargets'][c]
    if t is None: continue
    residual=[]
    for m in range(12):
      parts=sum(t[f][m] for f in ['QKKM','QRejection','QStaticPump','QRltPump','QRoomFan','QLFc'])
      residual.append(abs(parts-t['QKEB'][m]))
    ck(f'{v["id"]} {c} QKEB component identity',max(residual)<=0.04,f'max residual={max(residual):.5f}')
# Exact anti-shift anchors from final 2025 tables.
def V(doc,id): return next(x for x in doc['variants'] if x['id']==id)
ck('H5057 V3 site Jan Qh* anchor',abs(V(h57,'H5057-V3')['targets']['site']['QhStar'][0]-102409.31)<1e-9)
ck('H5057 V3 site Jul QC,RLT anchor',abs(V(h57,'H5057-V3')['targets']['site']['QCrlt'][6]-11779.53)<1e-9)
ck('H5058 V3 ref Mar QKEB anchor',abs(V(h58,'H5058-V3')['finalTargets']['reference']['QKEB'][2]-1624.63)<1e-9)
ck('H5058 V4 ref Jul QKEB anchor',abs(V(h58,'H5058-V4')['finalTargets']['reference']['QKEB'][6]-102939.04)<1e-9)
ck('H5058 V4 site Jul QKEB anchor',abs(V(h58,'H5058-V4')['finalTargets']['site']['QKEB'][6]-58537.90)<1e-9)
# V2 reference sentinel is deliberately mandatory: no alpha.12 closure while it is absent.
v2=V(h58,'H5058-V2')['finalTargets']['reference']
ck('H5058 V2 reference Table 8 present',v2 is not None)
if v2 is not None:
  ck('H5058 V2 Table 8 source tag',V(h58,'H5058-V2').get('sourceTables',{}).get('reference')=='Table 8')
  ck('H5058 V2 Table8 Jun QKEB anchor',abs(v2['QKEB'][5]-31147.77)<1e-9)
  ck('H5058 V2 Table8 Jul QKKM anchor',abs(v2['QKKM'][6]-13778.83)<1e-9)
  ck('H5058 V2 Table8 Aug QLFc anchor',abs(v2['QLFc'][7]-17320.53)<1e-9)
  sums={f:round(sum(v2[f]),2) for f in ['QKKM','QRejection','QStaticPump','QRltPump','QRoomFan','QLFc','QKEB']}
  expected={'QKKM':34262.37,'QRejection':18934.93,'QStaticPump':0.0,'QRltPump':815.31,'QRoomFan':0.0,'QLFc':53873.59,'QKEB':107886.20}
  ck('H5058 V2 Table8 annual displayed sums',all(abs(sums[k]-expected[k])<1e-9 for k in expected),sums)
# Claim gates.
ck('H5057 oracle acceptance metadata 8/8',a57.get('validationOracleClosed') is True and a57.get('validationClimateTargetSetsTranscribed')==8)
ck('H5058 oracle acceptance metadata 8/8',a58.get('validationOracleClosed') is True and a58.get('validationFinalTargetSetsTranscribed')==8)
ck('H5057 compiled acceptance remains false',a57.get('compiledProductionExecutions')==0 and a57.get('numericallyAccepted')==0 and a57.get('H5057_2NumericallyAccepted') is False)
ck('H5058 compiled acceptance remains false',a58.get('compiledProductionExecutions')==0 and a58.get('numericallyAccepted')==0 and a58.get('H5058_2NumericallyAccepted') is False)
# Prevent target contamination of production source.
prod='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in (ROOT/'src').rglob('*.cs')).lower()
for marker in ['h5057-2-alpha12-targets','h5058-2-alpha12-targets','102409.31','102939.04','58537.9']:
  ck('validation oracle absent from production '+marker,marker.lower() not in prod)
ck('2024 H5058 target import absent','h 5058-2:2024' not in (ROOT/'validation/H5058_2_2025/h5058-2-alpha12-targets.json').read_text(encoding='utf-8').lower())
failed=[x for x in checks if not x[1]]
print(f'\nchecks={len(checks)} failed={len(failed)}')
print('RESULT:',1 if failed else 0)
sys.exit(1 if failed else 0)
