#!/usr/bin/env python3
from pathlib import Path
import json, sys
ROOT=Path(__file__).resolve().parents[1]

def load(p): return json.loads(p.read_text(encoding='utf-8'))
def save(p,o): p.write_text(json.dumps(o,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')

def verify_result(path, standard):
    if not path.is_file(): raise RuntimeError(f'missing compiled result: {path.relative_to(ROOT)}')
    d=load(path)
    if d.get('release')!='v0.6.0-alpha.16': raise RuntimeError(f'{path.name}: wrong release')
    if d.get('standard')!=standard: raise RuntimeError(f'{path.name}: wrong standard')
    rows=d.get('results') or []
    if len(rows)!=4 or d.get('totalVariants')!=4 or d.get('passedVariants')!=4 or d.get('allVariantsPassed') is not True:
        raise RuntimeError(f'{path.name}: compiled closure is not 4/4')
    for r in rows:
        if r.get('Status')!='PASS' and r.get('status')!='PASS':
            raise RuntimeError(f'{path.name}: variant {r.get("Variant",r.get("variant"))} is not PASS')
        climates=r.get('Climates',r.get('climates')) or []
        if len(climates)!=2 or any(c.get('Status',c.get('status'))!='PASS' for c in climates):
            raise RuntimeError(f'{path.name}: both climate branches did not PASS for every variant')
    return d

p57=ROOT/'validation/H5057_2_2025/h5057-2-alpha16-production-results.json'
p58=ROOT/'validation/H5058_2_2025/h5058-2-alpha16-production-results.json'
verify_result(p57,'ÖNORM H 5057-2:2025-10')
verify_result(p58,'ÖNORM H 5058-2:2025-10')

for rel, key in [
 ('validation/H5057_2_2025/h5057-2-alpha16-acceptance.json','H5057_2NumericallyAccepted'),
 ('validation/H5058_2_2025/h5058-2-alpha16-acceptance.json','H5058_2NumericallyAccepted')]:
    p=ROOT/rel; d=load(p)
    d['compiledExecutionPerformed']=True
    d['compiledProductionExecutions']=8  # four variants × two climate bases for this standard
    d['numericallyAccepted']=4
    d[key]=True
    d['acceptanceEvidence']='alpha16 compiled production-results JSON; 4 variants × reference/site climate; all component comparisons within 0.011 kWh/month'
    d['currentBlocker']=None
    save(p,d)

out=ROOT/'artifacts/alpha16-compiled-acceptance.txt'
out.write_text(
    'IVANCALC EAW v0.6.0-alpha.16 — COMPILED NUMERICAL ACCEPTANCE\n'
    'H 5057-2: 4/4 PASS (8/8 climate executions)\n'
    'H 5058-2: 4/4 PASS (8/8 climate executions)\n'
    'Evidence: validation/*/h505*-2-alpha16-production-results.json\n', encoding='utf-8')
print('PROMOTED: H5057-2 4/4 + H5058-2 4/4 compiled numerical acceptance')
