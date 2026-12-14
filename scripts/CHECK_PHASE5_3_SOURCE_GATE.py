#!/usr/bin/env python3
from __future__ import annotations
import hashlib, json, re, subprocess, sys, xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path

root=Path(__file__).resolve().parents[1]
art=root/'artifacts/phase5.3-h5056-conventional-generators-unresolved-semantics'
art.mkdir(parents=True,exist_ok=True)
release='0.6.0-alpha.81-phase5.3-h5056-conventional-generators-unresolved-semantics'
checks=[]; errors=[]
def check(name, cond, detail):
    checks.append({'name':name,'passed':bool(cond),'detail':detail})
    if not cond: errors.append(f'{name}: {detail}')
def text(rel): return (root/rel).read_text(encoding='utf-8-sig')

# release / solution
props=ET.parse(root/'Directory.Build.props').getroot()
suffix=next((x.text for x in props.iter() if x.tag.endswith('VersionSuffix')),None)
check('release_suffix', suffix=='alpha.81-phase5.3-h5056-conventional-generators-unresolved-semantics', repr(suffix))
runtime=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs')
check('runtime_release', f'public const string Release = "{release}"' in runtime, 'GH runtime marker')
sln=text('history/solutions/Phase53.All.sln'); pc=len(re.findall(r'^Project\(',sln,re.M))
check('solution_projects',pc==84,f'projects={pc}')
check('phase53_project','IVANCALC.Eaw.H5056.Phase53.Tests' in sln,'dedicated test project')
for rel in ['tests/IVANCALC.Eaw.H5056.Phase53.Tests/IVANCALC.Eaw.H5056.Phase53.Tests.csproj','Directory.Build.props']:
    try: ET.parse(root/rel); ok=True; d='valid XML'
    except Exception as e: ok=False; d=str(e)
    check('xml_'+Path(rel).name,ok,d)

# canonical GH registry and critical JSON
critical=['grasshopper_component_contract_v1.json','grasshopper_typed_goo_contract_v1.json','grasshopper_enum_contract_v1.json','grasshopper_catalog_id_contract_v1.json','grasshopper_serialization_contract_v1.json','grasshopper_clean_runtime_policy_v1.json']
for n in critical:
    try:
        d=json.loads(text('specification/phase4/'+n)); check('json_'+n,d.get('release')==release,f"release={d.get('release')!r}")
    except Exception as e: check('json_'+n,False,str(e))
p=subprocess.run([sys.executable,str(root/'scripts/CHECK_PHASE5_1_CONTRACT_REGISTRY.py')],cwd=root,text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=60)
check('canonical_registry',p.returncode==0,p.stdout.strip().splitlines()[-1] if p.stdout.strip() else f'exit={p.returncode}')

# Phase 5.3 source semantics
sem=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056ConventionalGeneratorSourceSemantics.cs')
for finding in ['AUD-H5056-001','AUD-H5056-003','AUD-H5056-004','AUD-H5056-006','AUD-H5056-007','AUD-H5056-008','AUD-H5056-009','AUD-H5056-010']:
    check('semantic_'+finding,finding in sem,finding)
for marker in ['EAW-H5056-AUX-236','EAW-H5056-GEN-114','EAW-H5056-AUX-235-252','EAW-H5056-GEN-PART2-SNAPSHOT','EAW-H5056-DIST-LEGACY-024','EAW-H5056-PH53-BLOCKED']:
    check('code_'+marker,marker in sem,marker)
check('generic_block_guard','EnsureProductionExecutionAllowed' in sem and 'validationOnlyContext' in sem,'production/validation separation')

# AUD-009 current-vs-legacy pipe row
catalog=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs')
nwg_match=re.search(r'Pre\(H5056HeatingDhwPreset\.NwgDistrictHeating60_35.*?SteelBranchPipeHeatEmissionWattsPerMetre,\s*([0-9.]+)',catalog,re.S)
check('nwg_current_pipe',nwg_match is not None and nwg_match.group(1)=='0.20',f"NWG={nwg_match.group(1) if nwg_match else 'missing'}")
check('nwg_no_024','NwgDistrictHeating60_35' in catalog and not re.search(r'NwgDistrictHeating60_35.*?0\.24',catalog[ catalog.find('NwgDistrictHeating60_35'): catalog.find('NwgDistrictHeating60_35')+1400],re.S),'ordinary NWG preset contains no 0.24')
pipe=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056PipeInsulationCatalog.cs')
check('legacy_024_typed','EqualDiameterPre2025 => 0.24' in pipe,'pre-2025 row retained')
profiles=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056ExecutionProfiles.cs')
check('legacy_evidence_only','LegacyPre2025PipeRowEvidence' in profiles and 'ValidationOnly: true' in profiles and 'ProductionEligible: false' in profiles,'legacy evidence profile')
check('production_no_targets','ReconciledProduction' in profiles and re.search(r'ReconciledProduction.*?UsesH5056Part2Targets:\s*false',profiles,re.S) is not None,'production target independence')
check('target_inverse_validation_only',re.search(r'TargetImpliedHiddenStateDiagnostics.*?ProductionEligible:\s*false.*?ValidationOnly:\s*true.*?UsesH5056Part2Targets:\s*true',profiles,re.S) is not None,'target inversion evidence-only')

# AUD-004 Eq236 hard fail
aux=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AuxiliaryEnergyCalculator.cs')
check('eq236_throw_call','H5056ConventionalGeneratorSourceSemantics.ThrowEq236UndefinedPower();' in aux,'undefined P_TW,BE fails closed')
check('eq236_old_binding_removed','Eq236DhwBiomassFeedBlowerAuxiliary(dhwNominalPowerPerSystem' not in aux,'no P_TW,KN binding')
check('eq236_old_comment_removed','receives P_TW,KN as explicit interpretation basis' not in aux,'stale interpretation removed')

# AUD-006 and integration closure propagation
gen=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingGenerationCalculator.cs')
check('eq114_nonclosure','row.Eq114SourceStatus != H5056Eq114SourceStatus.ReconciledNoStorageSourceGapEq48Analogy' in gen,'generation closure discriminator')
full=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs')
for marker in ['EnsureProductionExecutionAllowed(definition.Preset, executionContext.ValidationOnlyContext)','(exactGeneration?.SourceClosed ?? true)','(exactAuxiliary?.Diagnostics.SourceClosed ?? true)','SourceSemanticsClosedForPreset(metadata.Preset)']:
    check('full_'+hashlib.md5(marker.encode()).hexdigest()[:8],marker in full,marker)
check('readiness_phase53','Phase53RepairCandidate' in catalog and 'ProductionExecutionAllowedForPreset(Preset)' in catalog,'public readiness includes Phase5.3 execution policy')
contracts=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs')
check('readiness_profile','AT2025-H5056-Phase5.3-RepairCandidate-v1' in contracts,'Phase5.3 readiness profile')

# Phase 5.2 invariants must survive
annex=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AnnexD.cs')
for m in ['ActualOrVirtualDwellingUnitCount','VirtualUnitReferenceAreaSquareMetres','building.NumberOfDwellingUnits','EAW-H5056-ANNEXD-002']:
    check('p52_annex_'+m,m in annex,m)
storage=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingStorageCatalog.cs')
for m in ['0.5 + 0.25 * Math.Pow(volumeLitres, 0.4)','25.0 * nominalPowerKilowatts','EAW-H5056-WS-033']:
    check('p52_storage_'+hashlib.md5(m.encode()).hexdigest()[:8],m in storage,m)
check('no_declared_loss','DeclaredLossFraction' not in ''.join(text(str(p.relative_to(root))) for p in (root/'src').rglob('*.cs')),'no declared-loss bypass in source')

# Dedicated test discriminators
test=text('tests/IVANCALC.Eaw.H5056.Phase53.Tests/Program.cs')
for m in ['0.20','0.24','EAW-H5056','AUD-H5056-006','AUD-H5056-008','TargetImpliedHiddenStateDiagnostics','EnsureProductionExecutionAllowed']:
    check('test_'+hashlib.md5(m.encode()).hexdigest()[:8],m in test,m)
check('test_no_expectedheb','ExpectedHeb' not in test,'no Part2 expected HEB oracle in dedicated test')

# C# delimiter sanity for changed files
changed=[
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056ConventionalGeneratorSourceSemantics.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AuxiliaryEnergyCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingGenerationCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056ExecutionProfiles.cs',
'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs',
'tests/IVANCALC.Eaw.H5056.Phase53.Tests/Program.cs']
def strip_cs(s):
    out=[]; i=0; state='code'; n=len(s)
    while i<n:
        c=s[i]; d=s[i+1] if i+1<n else ''
        if state=='code':
            if c=='/' and d=='/': state='line'; i+=2; continue
            if c=='/' and d=='*': state='block'; i+=2; continue
            if c=='@' and d=='"': state='verbatim'; i+=2; continue
            if c=='"': state='string'; i+=1; continue
            if c=="'": state='char'; i+=1; continue
            out.append(c); i+=1; continue
        if state=='line':
            if c=='\n': state='code'; out.append('\n')
            i+=1; continue
        if state=='block':
            if c=='*' and d=='/': state='code'; i+=2
            else: i+=1
            continue
        if state=='string':
            if c=='\\': i+=2
            elif c=='"': state='code'; i+=1
            else: i+=1
            continue
        if state=='verbatim':
            if c=='"' and d=='"': i+=2
            elif c=='"': state='code'; i+=1
            else: i+=1
            continue
        if state=='char':
            if c=='\\': i+=2
            elif c=="'": state='code'; i+=1
            else: i+=1
    return ''.join(out)
def balanced(s):
    pairs={')':'(',']':'[','}':'{'}; st=[]
    for c in s:
        if c in '([{': st.append(c)
        elif c in ')]}':
            if not st or st.pop()!=pairs[c]: return False
    return not st
for rel in changed:
    check('delim_'+Path(rel).name,balanced(strip_cs(text(rel))),rel)

# package hygiene
bad_dirs=[]
for p in root.rglob('*'):
    if p.is_dir() and p.name.lower() in {'bin','obj'}: bad_dirs.append(str(p.relative_to(root)))
check('no_bin_obj',not bad_dirs,'none' if not bad_dirs else '; '.join(bad_dirs[:10]))
licensed=[]
for p in root.rglob('*.pdf'):
    low=p.name.lower()
    if 'oenorm' in low or 'h_5056' in low or 'h5056' in low or 'austrian' in low: licensed.append(str(p.relative_to(root)))
check('no_licensed_norm_pdf',not licensed,'none' if not licensed else '; '.join(licensed[:10]))

result={'release':release,'generatedUtc':datetime.now(timezone.utc).isoformat(),'gate':'PHASE5_3_SOURCE_STATIC','checksPassed':sum(c['passed'] for c in checks),'checksTotal':len(checks),'errors':errors,'checks':checks,'freshDotnetCompile':'NOT_EXECUTED_BY_THIS_STATIC_GATE','normativeClaim':'SOURCE/STATIC HARDENING ONLY; NOT H5056-2 RECERTIFICATION'}
(art/'PHASE5_3_SOURCE_AUDIT.json').write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
with (art/'logs/source-static-gate.log').open('w',encoding='utf-8') as f:
    for c in checks: f.write(('PASS' if c['passed'] else 'FAIL')+' | '+c['name']+' | '+c['detail']+'\n')
    if errors: f.write('\nERRORS\n'+'\n'.join(errors)+'\n')
print(f"PHASE 5.3 SOURCE GATE {'PASS' if not errors else 'FAIL'} | {sum(c['passed'] for c in checks)}/{len(checks)} checks")
if errors:
    for e in errors: print('FAIL | '+e)
    sys.exit(1)
