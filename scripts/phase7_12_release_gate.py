#!/usr/bin/env python3
from pathlib import Path
import json,re
ROOT=Path(__file__).resolve().parents[1]
REL='0.7.12-alpha.1-phase7.12-iso52016-validation-at2025-raw-replay-closure'
issues=[]
def req(ok,msg):
    if not ok: issues.append(msg)
def read(rel):
    p=ROOT/rel
    req(p.is_file(), f'missing:{rel}')
    return p.read_text(encoding='utf-8') if p.is_file() else ''
props=read('Directory.Build.props')
gh=read('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
req('<VersionPrefix>0.7.12</VersionPrefix>' in props,'version-prefix')
req('alpha.1-phase7.12-iso52016-validation-at2025-raw-replay-closure' in props,'version-suffix')
req('<Version>0.7.12-alpha.1</Version>' in gh,'gh-version')
for rel in [
 'PHASE7_10_THERMAL_BALANCE_CONTRACT_REPORT.md','PHASE7_10_CHANGE_REGISTER.md','PHASE7_10_BUILD_VERIFICATION_REPORT.md',
 'PHASE7_11_ISO52016_VALIDATION_CLOSURE_REPORT.md','PHASE7_11_CHANGE_REGISTER.md',
 'PHASE7_12_AT2025_RAW_REPLAY_REPORT.md','PHASE7_12_CHANGE_REGISTER.md','PHASE7_12_BUILD_VERIFICATION_REPORT.md','PHASE7_12_RELEASE_MANIFEST.json']:
    req((ROOT/rel).is_file(),f'missing:{rel}')
closure_path=ROOT/'artifacts/phase7_12/raw-replay-closure.json'
common_path=ROOT/'artifacts/phase7_12/common-monthly-raw.json'
iso_closure_path=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/python_reference/standard_package/data/validation_closure_v097.json'
for p in [closure_path,common_path,iso_closure_path]: req(p.is_file(),f'missing:{p.relative_to(ROOT)}')
if closure_path.is_file():
    d=json.loads(closure_path.read_text())
    req(d['readyForRawFixtureReplay']['passed']==9 and d['readyForRawFixtureReplay']['total']==9,'raw-ready-9of9')
    req(d['heatingCases3And4']['passed']==12 and d['heatingCases3And4']['total']==16,'cases34-12of16')
    req(d['disposition']['commonMonthlyMethod']=='CLOSED_PASS','common-monthly-disposition')
    req(d['disposition']['nwgCases3And4']=='UPSTREAM_H5056_SOURCE_EDITION_BLOCKER','nwg-blocker-classification')
if common_path.is_file():
    d=json.loads(common_path.read_text())
    req(d['status']=='PASS' and d['checks']['total']==432,'common-monthly-432')
    req(d['maxAbsDeltaKWh']['heating'] <= 1e-10 and d['maxAbsDeltaKWh']['cooling'] <= 1e-10,'common-monthly-tolerance')
if iso_closure_path.is_file():
    d=json.loads(iso_closure_path.read_text())
    req(d['claim_gates']['all_current_routes_classified'] is True,'iso-routes-classified')
    req(d['claim_gates']['final_multi_case_clause72'] is False,'iso-no-clause72-overclaim')
    req(d['claim_gates']['whole_standard_fully_validated'] is False,'iso-no-whole-standard-overclaim')
# clean source package: generated build/cache and compiled binaries are forbidden
for p in ROOT.rglob('*'):
    rel=p.relative_to(ROOT)
    parts=set(rel.parts)
    if p.is_dir() and p.name in {'bin','obj','__pycache__','.pytest_cache'}:
        issues.append(f'generated-dir:{rel}')
    if p.is_file() and p.suffix.lower() in {'.dll','.pdb','.exe','.pyc'}:
        issues.append(f'compiled-or-cache-file:{rel}')
    if p.is_file() and p.suffix.lower() in {'.pdf','.docx'}:
        issues.append(f'licensed-document-in-source-release:{rel}')
if issues:
    print(f'FAIL phase7.12 release gate: {len(issues)} issue(s)')
    for x in issues[:120]: print(' -',x)
    raise SystemExit(1)
print('PASS phase7.12 clean release gate')
