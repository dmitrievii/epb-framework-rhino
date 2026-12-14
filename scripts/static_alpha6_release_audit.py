from pathlib import Path
import json, re, hashlib

root = Path(__file__).resolve().parents[1]
checks=[]
def ck(name, ok, detail=''):
    checks.append((name,bool(ok),detail))

def text(rel):
    return (root/rel).read_text(encoding='utf-8', errors='replace')

release='v0.6.0-alpha.6'
for rel in ['README.md','RELEASE_NOTES.md','STATUS.md','STATUS_GHA.md','GRASSHOPPER_QUICK_START.md','ARCHITECTURE_STAGE3_H5056_ALPHA6.md']:
    ck(rel+' alpha.6', release in text(rel), '')

props=text('Directory.Build.props')
ck('Directory.Build.props alpha.6','<VersionSuffix>alpha.6</VersionSuffix>' in props)
csproj=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
ck('Grasshopper csproj version','<Version>0.6.0-alpha.6</Version>' in csproj)
ck('Grasshopper distribution name','IVANCALC.Eaw-0.6.0-alpha.6-rhino8-net8.gha' in csproj)
for rel,needle in [
 ('build.bat','0.6.0-alpha.6'),
 ('scripts/BUILD_GHA.bat','0.6.0-alpha.6'),
 ('scripts/INSTALL_GHA.bat','0.6.0-alpha.6'),
 ('scripts/STAGE_GHA_PAYLOAD.ps1','0.6.0-alpha.6'),
 ('dist/README.txt','0.6.0-alpha.6'),
 ('scripts/RUN_STAGE3_H5056_ALPHA6_NUMERICAL_CLOSURE.bat','H5056_NUMERICAL_CLOSURE=1')]:
    ck(rel, needle in text(rel))

coverage=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs')
ck('full coverage requires numeric acceptance','H5056HeatingDhwCatalog.All.All(x => x.H5056_2NumericallyAccepted)' in coverage)
ck('no hard-coded true full coverage', not re.search(r'IsFullNormativeCoverage\s*=>\s*true', coverage))

defaults=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeDefaults.cs')
# All Base calls in the alpha.6 preset table intentionally keep sourceClosed=false.
ck('candidate full-system rows not source-closed', defaults.count(',false,"H 5056-2') >= 1 and 'sourceClosed: true' not in defaults)

full=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs')
for token in ['Eq14MonthlyHeatingEnergyDemand','Eq15MonthlyHeatingEnergyDemand','Eq16MonthlyDhwHeatingEnergyDemand','Eq19HeatingGainLossRatio']:
    ck('full solver '+token, token in full)
ck('old additive HEB shortcut absent','requiredH + requiredTw + generation' not in full and 'requiredH + requiredTw + genH' not in full)
ck('DHW handoff double-count guard','building.HeatGainsHeating[i] - pre.RecoverableDhwLossesKilowattHours[i]' in full)

corpus_path=root/'validation/H5056_2_2025/full/h5056-2-numerical-closure-corpus.json'
accept_path=root/'validation/H5056_2_2025/full/h5056-2-alpha6-acceptance.json'
report_path=root/'artifacts/h5056-alpha6-numerical-closure-report.txt'
ck('closure corpus exists',corpus_path.is_file())
ck('acceptance state exists',accept_path.is_file())
ck('closure report exists',report_path.is_file())
if corpus_path.is_file():
    corpus=json.loads(corpus_path.read_text())
    cases=corpus.get('cases',[])
    ck('closure corpus 35 cases',len(cases)==35,str(len(cases)))
    ready=sum(c.get('upstreamStatus') in {'READY_REAL_RK','READY_REAL_SK'} for c in cases)
    fall2=sum(c.get('upstreamStatus')=='BLOCKED_REFERENCE_SCENARIO' for c in cases)
    input_block=sum(c.get('upstreamStatus')=='BLOCKED_INPUT_TRANSCRIPTION' for c in cases)
    ck('20 runtime-ready upstream cases',ready==20,str(ready))
    ck('10 Fall2 reference-scenario blockers',fall2==10,str(fall2))
    ck('5 input-transcription blockers',input_block==5,str(input_block))
if accept_path.is_file():
    acc=json.loads(accept_path.read_text())
    summary=acc.get('summary',{})
    ck('alpha6 acceptance does not claim closure',not acc.get('isFullNormativeCoverage',False))
    ck('no false PASS without compiled results',summary.get('pass',0)==0,str(summary.get('pass')))

# Compare public GH component sources byte-for-byte with alpha.5 snapshot if available in sibling original archive extraction.
# The alpha.6 tree itself carries no baseline duplicate; static_h5056_alpha6_numerical_closure.py performs the exact comparison.
component_dir=root/'src/IVANCALC.Eaw.Grasshopper/Components'
component_files=sorted(p for p in component_dir.glob('*.cs'))
ck('public component sources present',len(component_files)>=10,str(len(component_files)))
ck('single primary H5056 component',sum(p.name=='EawHeatingDhwComponent.cs' for p in component_files)==1)

bad=[]
for p in root.rglob('*'):
    if not p.is_file(): continue
    rel=p.relative_to(root).as_posix()
    low=rel.lower()
    if '/bin/' in '/'+low or '/obj/' in '/'+low or low.endswith('.dll') or low.endswith('.gha') or low.endswith('.pdb'):
        bad.append(rel)
ck('no accidental compiled payload',not bad, '; '.join(bad[:10]))

# Historical inventories are removed before final inventory generation.
ck('old alpha5 inventory removed',not (root/'PACKAGE_INVENTORY_v0.6.0-alpha.5.csv').exists())
ck('old alpha5 checksums removed',not (root/'SHA256SUMS_v0.6.0-alpha.5.txt').exists())

out=[]
fail=0
for name,ok,detail in checks:
    if not ok: fail+=1
    out.append(('PASS' if ok else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
out.append(f'checks={len(checks)} failed={fail}')
body='PASS — IVANCALC EAW v0.6.0-alpha.6 release audit\n'+'\n'.join(out) if fail==0 else 'FAIL — IVANCALC EAW v0.6.0-alpha.6 release audit\n'+'\n'.join(out)
print(body)
(root/'artifacts/alpha6-release-audit.txt').write_text(body+'\n',encoding='utf-8')
raise SystemExit(1 if fail else 0)
