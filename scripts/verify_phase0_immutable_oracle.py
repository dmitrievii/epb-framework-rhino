#!/usr/bin/env python3
import json, hashlib, pathlib, sys
root=pathlib.Path(__file__).resolve().parents[1]
oracle=root/'validation'/'AT2025_IMMUTABLE_ORACLE'
def sha(p):
 h=hashlib.sha256()
 with open(p,'rb') as f:
  for b in iter(lambda:f.read(1024*1024),b''): h.update(b)
 return h.hexdigest()
lock=oracle/'ORACLE_LOCK.sha256'
errors=[]
for line in lock.read_text(encoding='utf-8').splitlines():
 if not line.strip(): continue
 expected, rel=line.split('  ',1)
 p=oracle/rel
 if not p.exists(): errors.append(f'MISSING {rel}'); continue
 actual=sha(p)
 if actual!=expected: errors.append(f'HASH {rel}: {actual} != {expected}')
h50=json.loads((oracle/'H5050_2_2025/oracle.json').read_text(encoding='utf-8'))
h56=json.loads((oracle/'H5056_2_2025/oracle.json').read_text(encoding='utf-8'))
h58=json.loads((oracle/'H5058_2_2025/oracle.json').read_text(encoding='utf-8'))
checks=[
 ('H5050 result sets',h50['summary']['resultSets'],44),('H5050 tables',h50['summary']['numberedTables'],132),
 ('H5056 vectors',h56['summary']['monthlyHEBVectors'],113),('H5056 monthly cells',h56['summary']['monthlyDisplayCells'],1356),('H5056 annual',h56['summary']['annualSpecificIndicators'],113),
 ('H5058 states',h58['summary']['validationStates'],8),('H5058 monthly cells',h58['summary']['monthlyDisplayCells'],1344),('H5058 sums',h58['summary']['publishedSumCells'],112)]
for name,a,e in checks:
 if a!=e: errors.append(f'COUNT {name}: {a} != {e}')
if errors:
 print('PHASE0 ORACLE VERIFY FAIL')
 for e in errors: print(' -',e)
 sys.exit(1)
print('PHASE0 ORACLE VERIFY PASS')
for name,a,e in checks: print(f'  {name}: {a}/{e}')
print(f'  locked files: {sum(1 for l in lock.read_text().splitlines() if l.strip())}')
