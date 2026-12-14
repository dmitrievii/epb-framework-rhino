#!/usr/bin/env python3
from pathlib import Path
from collections import defaultdict, Counter
import hashlib, json, re, sys

ROOT = Path(__file__).resolve().parents[1]
MANIFEST = ROOT / 'specification/phase7_22/grasshopper_contract_freeze_stage_a_v1.json'
errors=[]; checks=0

def ck(ok,name,detail=''):
    global checks
    checks+=1
    if not ok: errors.append(f'FAIL {name}: {detail}')

def tree_hash(path: Path):
    h=hashlib.sha256(); n=0
    for f in sorted(x for x in path.rglob('*') if x.is_file() and not any(p in {'bin','obj','.git','.vs','__pycache__','.pytest_cache'} for p in x.parts)):
        rel=f.relative_to(path).as_posix().encode('utf-8'); data=f.read_bytes()
        h.update(len(rel).to_bytes(4,'big')); h.update(rel); h.update(len(data).to_bytes(8,'big')); h.update(data); n+=1
    return n,h.hexdigest()

m=json.loads(MANIFEST.read_text(encoding='utf-8'))
ck(m['schemaId']=='IVANCALC_EAW_GH_CONTRACT_FREEZE_STAGE_A_V1','schema id',m.get('schemaId'))
ck(m['release']=='0.7.22-alpha.1-phase7.22-stage-a-contract-freeze','release',m.get('release'))
ck(m['baselineConcreteGrasshopperComponents']==85,'baseline component count',m.get('baselineConcreteGrasshopperComponents'))
ck(m['phase4CanonicalContractComponents']==51,'phase4 count',m.get('phase4CanonicalContractComponents'))

# Freeze actual source GUID identities. Real Rhino ZoneGenerator and strict-stub surrogate intentionally share one GUID.
raw=[]
for p in sorted((ROOT/'src/IVANCALC.Eaw.Grasshopper/Components').glob('*.cs')):
    t=p.read_text(encoding='utf-8')
    for gm in re.finditer(r'public override Guid ComponentGuid\s*=>\s*new(?: Guid)?\("([0-9A-Fa-f-]{36})"\)',t):
        before=t[:gm.start()]
        classes=list(re.finditer(r'(?:public|internal) sealed class\s+(\w+)\s*:',before))
        if classes: raw.append((gm.group(1).lower(),classes[-1].group(1),p.relative_to(ROOT).as_posix()))
by=defaultdict(list)
for row in raw: by[row[0]].append(row)
source_guids=set(by)
manifest_guids={x['componentGuid'].lower() for x in m['components']}
ck(len(source_guids)==85,'source unique GH GUID count',len(source_guids))
ck(source_guids==manifest_guids,'manifest/source GUID exact set',f'missing={sorted(source_guids-manifest_guids)} extra={sorted(manifest_guids-source_guids)}')
ck(len(m['components'])==85,'manifest component rows',len(m['components']))
ck(len(manifest_guids)==85,'manifest GUID unique',len(manifest_guids))
aliases={g:[x[1] for x in xs] for g,xs in by.items() if len(xs)>1}
ck(aliases=={'a37a4e9a-ab61-4d9f-9bb1-2e183c06f6d3':['ZoneGeneratorWorkflowStubComponent','ZoneGeneratorComponent']},'only intentional compile-time GUID alias',aliases)

# Historical Phase-4 canonical contract remains an exact subset.
phase4=json.loads((ROOT/'specification/phase4/grasshopper_component_contract_v1.json').read_text(encoding='utf-8'))
phase4_guids={c['componentGuid'].lower() for c in phase4['components']}
ck(len(phase4_guids)==51,'phase4 GUID count',len(phase4_guids))
ck(phase4_guids <= manifest_guids,'all phase4 GUIDs frozen',len(phase4_guids-manifest_guids))

# Stage A is an exposure no-op; migration intent is declarative only.
ck(all(x['currentExposure'].lower()==x['effectiveStageAExposure'].lower() for x in m['components']),'stage A exposure no-op')
policies=Counter(x['migrationPolicy'] for x in m['components'])
ck(sum(policies.values())==85,'migration policy coverage',policies)
ck(all(x['targetStage']!='' for x in m['components']),'target stage present')
ck(all(x['targetStage'] in {'-','B','C','D','E','F'} for x in m['components']),'target stages valid',sorted({x['targetStage'] for x in m['components']}))
ck(all(x['targetStage']!='-' for x in m['components'] if x['migrationPolicy'] not in {'Preserve'}),'non-preserve policy has stage')

# High-risk merge/replacement identities are explicitly frozen before their later implementation.
expected={
 'WeatherDataComponent':('LegacyShimAfterReplacement','B','Climate'),
 'UseContextComponent':('LegacyShimAfterReplacement','B','Indoor Conditions'),
 'OccupancyProfileComponent':('LegacyShimAfterReplacement','B','Indoor Conditions'),
 'EawGeometryWindowConstructionComponent':('NewCanonicalWithLegacyShim','B','Window Construction'),
 'EawProjectModelComponent':('LegacyShimAfterReplacement','C','EPB Model'),
 'ResolvedEpbModelComponent':('LegacyShimAfterReplacement','C','EPB Model'),
 'EpbThermalBalanceComponent':('LegacyShimAfterReplacement','C','Calculate'),
 'HourlySystemContextComponent':('LegacyShimAfterReplacement','D','Systems'),
 'AdaptiveControlSignalsComponent':('ValidationOnlyAfterReplacement','E','Adaptive Signals — Validation'),
}
rows={x['className']:x for x in m['components']}
for cls,(policy,stage,successor) in expected.items():
    x=rows.get(cls)
    ck(x is not None,f'{cls} frozen')
    if x:
        ck((x['migrationPolicy'],x['targetStage'],x['successorConcept'])==(policy,stage,successor),f'{cls} migration tuple',(x['migrationPolicy'],x['targetStage'],x['successorConcept']))

# No physics/normative source drift is allowed in Stage A.
for rel,expected_tree in m['frozenPhysicsTrees'].items():
    n,sha=tree_hash(ROOT/rel)
    ck(n==expected_tree['files'],f'physics tree files {rel}',f'{n} != {expected_tree["files"]}')
    ck(sha==expected_tree['sha256'],f'physics tree hash {rel}',f'{sha} != {expected_tree["sha256"]}')

# Release identity is explicit in source build metadata and runtime contract.
props=(ROOT/'Directory.Build.props').read_text(encoding='utf-8')
rt=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawComponentContractFreeze.cs').read_text(encoding='utf-8')
csproj=(ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
ck('<VersionPrefix>0.7.22</VersionPrefix>' in props,'VersionPrefix')
ck('<VersionSuffix>alpha.1-phase7.22-stage-a-contract-freeze</VersionSuffix>' in props,'VersionSuffix')
ck('0.7.22-alpha.1-phase7.22-stage-a-contract-freeze' in rt,'runtime freeze release')
ck('IVANCALC.Eaw.Grasshopper.Contracts.stage-a-freeze.json' in csproj,'freeze manifest embedded')
ck('<Version>0.7.22-alpha.1</Version>' in csproj,'Grasshopper assembly version')
ck('0.7.22-alpha.1-phase7.22-stage-a-contract-freeze+AT2025' in csproj,'Grasshopper informational version')
ck('IVANCALC.Eaw-0.7.22-alpha.1-phase7.22-stage-a-contract-freeze-rhino8-net8.gha' in csproj,'distribution GHA identity')
ck((ROOT/'specification/phase7_22/EPB_Rhino_Unified_Remediation_Spec_2026-08-27.md').exists(),'unified remediation spec packaged')

if errors:
    print(f'PHASE 7.22 STAGE A STATIC GATE FAILED: {len(errors)}/{checks}')
    print('\n'.join(errors))
    sys.exit(1)
print(f'PHASE 7.22 STAGE A STATIC GATE PASS: {checks} checks')
print('migration policies:',dict(sorted(policies.items())))
