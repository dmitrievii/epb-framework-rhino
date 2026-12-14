#!/usr/bin/env python3
from __future__ import annotations
import hashlib, json, re, sys
from pathlib import Path

root=Path(sys.argv[1] if len(sys.argv)>1 else Path(__file__).resolve().parents[1])
spec=root/'specification/phase4'
art=root/'artifacts/phase4.0-grasshopper-component-contract-freeze'
errors=[]
def check(cond,msg):
    if not cond: errors.append(msg)

def load(name):
    p=spec/name
    check(p.exists() and p.stat().st_size>0,f'missing {p}')
    return json.loads(p.read_text(encoding='utf-8'))

components=load('grasshopper_component_contract_v1.json')
goo=load('grasshopper_typed_goo_contract_v1.json')
enums=load('grasshopper_enum_contract_v1.json')
serialization=load('grasshopper_serialization_contract_v1.json')
legacy=load('grasshopper_legacy_guid_reservation_v1.json')
formal=json.loads((art/'FORMAL_PHASE4_0_GRASSHOPPER_CONTRACT_FREEZE_PASS.json').read_text())
build=json.loads((art/'platform-independent-build-summary.json').read_text())

check(components['schemaVersion']=='1.0.0','component schema version')
check(components['contractStatus']=='FROZEN','component contract not frozen')
check(len(components['components'])==52,'component count != 52')
check(components['counts']=={'components':52,'publicComponents':33,'advancedComponents':14,'auditComponents':5},'declared component counts')
check(len(goo['gooTypes'])==43,'goo count != 43')
check(len(enums['enums'])==44,'enum count != 44')
check(len(legacy['legacyComponents'])==16,'legacy count != 16')
check(formal['status']=='PASS' and formal['contractStatus']=='FROZEN','formal marker')
check(build=={'projects':70,'passed':70,'warnings':0,'errors':0,'status':'PASS'},'platform-independent build summary')
check(formal.get('platformIndependentBuild')=={'projects':70,'passed':70,'warnings':0,'errors':0},'formal build evidence')

cids=[x['contractId'] for x in components['components']]
cguids=[x['componentGuid'].lower() for x in components['components']]
gids=[x['typeId'] for x in goo['gooTypes']]
pguids=[x['parameterGuid'].lower() for x in goo['gooTypes']]
eids=[x['enumId'] for x in enums['enums']]
lguids=[x['componentGuid'].lower() for x in legacy['legacyComponents']]
for vals,name in [(cids,'component ids'),(cguids,'component guids'),(gids,'goo ids'),(pguids,'parameter guids'),(eids,'enum ids'),(lguids,'legacy guids')]:
    check(len(vals)==len(set(vals)),f'duplicate {name}')
check(set(cguids).isdisjoint(lguids),'canonical/legacy guid collision')
check(set(cguids).isdisjoint(pguids),'component/parameter guid collision')
check(set(lguids).isdisjoint(pguids),'legacy/parameter guid collision')

goo_set=set(gids); enum_set=set(eids)
for c in components['components']:
    for direction,key in [('Input','inputs'),('Output','outputs')]:
        ps=c[key]
        check([p['slot'] for p in ps]==list(range(len(ps))),f'{c["contractId"]} {direction} slot discontinuity')
        check(all(p['direction']==direction for p in ps),f'{c["contractId"]} {direction} metadata')
        check(len({p['name'].lower() for p in ps})==len(ps),f'{c["contractId"]} duplicate {direction} name')
        for p in ps:
            check(p['dataType'].lower() not in {'generic','object','dictionary','json'},f'{c["contractId"]}/{p["name"]} untyped payload')
            if p.get('gooTypeId'): check(p['gooTypeId'] in goo_set,f'{c["contractId"]}/{p["name"]} unknown goo')
            for accepted in p.get('acceptedGooTypeIds',[]): check(accepted in goo_set,f'{c["contractId"]}/{p["name"]} unknown accepted goo')
            if p.get('enumId'): check(p['enumId'] in enum_set,f'{c["contractId"]}/{p["name"]} unknown enum')
    check(any(p.get('gooTypeId')=='eaw.gh.diagnostics' for p in c['outputs']),f'{c["contractId"]} lacks diagnostics')

calc=next(x for x in components['components'] if x['contractId']=='eaw.calculate.complete')
check([x['name'] for x in calc['inputs']]==['Model','Run'],'calculate public inputs changed')
check(not any(x.get('enumId')=='ValidationReplayProfile' for x in calc['inputs']),'Part2 profile leaked into production calculation')
replay=next(x for x in components['components'] if x['contractId']=='eaw.audit.validation-replay')
check(any(x.get('enumId')=='ValidationReplayProfile' for x in replay['inputs']),'validation replay profile missing')

expected_keys=['contract_type_id','schema_major','schema_minor','schema_patch','normative_edition','core_contract_fingerprint','payload']
check(serialization['format']=='GH_IO_CHUNK_V1','serialization format')
check([x['key'] for x in serialization['requiredFields']]==expected_keys,'serialization field set/order')

# Recompute legacy source signatures with the same frozen lexical extraction.
comp_dir=root/'src/IVANCALC.Eaw.Grasshopper/Components'
for item in legacy['legacyComponents']:
    f=comp_dir/(item['className']+'.cs')
    check(f.exists(),f'legacy source missing {f}')
    if not f.exists(): continue
    t=f.read_text(encoding='utf-8',errors='ignore')
    gm=re.search(r'ComponentGuid\s*=>\s*new\("([^"]+)"\)',t)
    check(gm and gm.group(1).lower()==item['componentGuid'].lower(),f'legacy guid changed {item["className"]}')
    def params(sec):
        m=re.search(r'protected override void '+sec+r'\([^)]*\)\s*\{(.*?)(?=\n\s*\}|\n\s*public override|\n\s*protected override)',t,re.S)
        body=m.group(1) if m else ''
        out=[]
        for mm in re.finditer(r'p\.Add(\w+)Parameter\("([^"]+)",\s*"([^"]+)".*?GH_ParamAccess\.(item|list|tree)',body,re.S):
            out.append({'kind':mm.group(1),'name':mm.group(2),'nickname':mm.group(3),'access':mm.group(4).title()})
        return out
    sig={'inputs':params('RegisterInputParams'),'outputs':params('RegisterOutputParams')}
    actual=hashlib.sha256(json.dumps(sig,sort_keys=True,separators=(',',':')).encode()).hexdigest()
    check(actual==item['signatureSha256'],f'legacy signature changed {item["className"]}')

props=(root/'Directory.Build.props').read_text()
check('<VersionSuffix>alpha.71-phase4.0-grasshopper-component-contract-freeze</VersionSuffix>' in props,'release version suffix')
check((root/'src/IVANCALC.Eaw.Grasshopper.Contracts/IVANCALC.Eaw.Grasshopper.Contracts.csproj').exists(),'contract project missing')
check((root/'tests/IVANCALC.Eaw.Grasshopper.Contracts.Tests/IVANCALC.Eaw.Grasshopper.Contracts.Tests.csproj').exists(),'contract test project missing')
for required in ['GRASSHOPPER_COMPONENT_CONTRACT_FREEZE_v1.md','GRASSHOPPER_IMPLEMENTATION_ROADMAP_AFTER_PHASE4_0.md','grasshopper_component_registry_v1.csv','grasshopper_parameter_registry_v1.csv','grasshopper_catalog_id_contract_v1.json','grasshopper_legacy_migration_matrix_v1.csv']:
    check((spec/required).exists(),f'missing {required}')

if errors:
    for e in errors: print('FAIL:',e,file=sys.stderr)
    raise SystemExit(1)
print('PHASE 4.0 GRASSHOPPER CONTRACT STATIC VERIFY PASS')
print(f'components={len(cids)} goo={len(gids)} enums={len(eids)} legacy={len(lguids)}')
