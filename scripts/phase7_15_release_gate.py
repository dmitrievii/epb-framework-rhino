#!/usr/bin/env python3
from pathlib import Path
import hashlib, json
ROOT=Path(__file__).resolve().parents[1]
REL='0.7.15-alpha.3-phase7.15-windows-gha-coldload-hotfix'
issues=[]
def req(ok,msg):
    if not ok: issues.append(msg)
def text(rel):
    p=ROOT/rel; req(p.is_file(),f'missing:{rel}')
    return p.read_text(encoding='utf-8') if p.is_file() else ''
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def tree_hash(d):
    files=[p for p in d.rglob('*') if p.is_file() and not any(x in {'bin','obj','__pycache__','.pytest_cache'} for x in p.relative_to(d).parts)]
    h=hashlib.sha256()
    for p in sorted(files,key=lambda x:x.relative_to(d).as_posix()):
        rel=p.relative_to(d).as_posix().encode(); fh=sha(p).encode()
        h.update(rel+b'\0'+fh+b'\n')
    return len(files),h.hexdigest()
props=text('Directory.Build.props'); gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
req('<VersionPrefix>0.7.15</VersionPrefix>' in props,'version-prefix')
req('alpha.3-phase7.15-windows-gha-coldload-hotfix' in props,'version-suffix')
req('<Version>0.7.15-alpha.3</Version>' in gh,'gh-version')
for rel in ['PHASE7_15_CHANGE_REGISTER.md','PHASE7_15_ISO13790_PRIMARY_SOURCE_RECONCILIATION.md','PHASE7_15_BUILD_VERIFICATION_REPORT.md','PHASE7_15_RELEASE_MANIFEST.json','artifacts/phase7_15/iso13790_primary_pdf_census.json']:
    req((ROOT/rel).is_file(),f'missing:{rel}')
std=text('src/EPB/Standards/ISO/ISO_13790/IVANCALC.Epb.Iso13790/Iso13790Standard.cs')
req('PrimaryStandardPdfReconciled = true' in std,'primary-pdf-flag')
req('ISO13790-SRC-001' in std,'source-issue-id')
req('PASS_WITH_CLASSIFIED_SOURCE_ISSUE_ISO13790_SRC_001' in std,'source-gate')
census=ROOT/'artifacts/phase7_15/iso13790_primary_pdf_census.json'
if census.is_file():
    d=json.loads(census.read_text())
    req(d.get('pass') is True,'primary-census-pass')
    req(d.get('pdfSha256')=='7d5e89990dd6e8d42673053eb9280d4ea131e26dd05c91e1f5570997f972feb8','primary-pdf-sha')
    req(d.get('pdfPages')==172,'primary-pdf-pages')
    req(d.get('equations',{}).get('matchedOnExpectedPage')==153 and not d.get('equations',{}).get('missing') and not d.get('equations',{}).get('pageMismatches'),'equation-census')
    req(d.get('tables',{}).get('matchedOnExpectedPage')==35 and not d.get('tables',{}).get('missing') and not d.get('tables',{}).get('pageMismatches'),'table-census')
raw=ROOT/'artifacts/phase7_12/raw-replay-closure.json'; common=ROOT/'artifacts/phase7_12/common-monthly-raw.json'
req(raw.is_file(),'missing:phase7_12 raw replay closure'); req(common.is_file(),'missing:phase7_12 common monthly evidence')
if raw.is_file():
    d=json.loads(raw.read_text()); req(d['readyForRawFixtureReplay']['passed']==9 and d['readyForRawFixtureReplay']['total']==9,'raw-9of9'); req(d['heatingCases3And4']['passed']==12 and d['heatingCases3And4']['total']==16,'cases34-12of16'); req(d['disposition']['commonMonthlyMethod']=='CLOSED_PASS','monthly-closed'); req(d['disposition']['nwgCases3And4']=='UPSTREAM_H5056_SOURCE_EDITION_BLOCKER','nwg-classification')
if common.is_file():
    d=json.loads(common.read_text()); req(d.get('status')=='PASS' and d.get('checks',{}).get('total')==432,'common-monthly-432'); req(d.get('maxAbsDeltaKWh',{}).get('heating',1)>1e-10 or False,'dummy') if False else None; req(d.get('maxAbsDeltaKWh',{}).get('heating',1)<=1e-10 and d.get('maxAbsDeltaKWh',{}).get('cooling',1)<=1e-10,'common-monthly-tolerance')
at=ROOT/'src/IVANCALC.Eaw.Normative.At2025'; n,h=tree_hash(at)
req(n==130,f'at2025-file-count:{n}')
req(h=='774ee722acdb5853b0ddc1feeca9e509ac702d3f58e62d8d741a58a0e705c8fa',f'at2025-tree-hash:{h}')
k=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016MonthlyBalanceKernel.cs'
req(k.is_file(),'missing:monthly-kernel')
if k.is_file(): req(sha(k)=='0b98f96843bf2ad5a15841e26b71f549c38e19cbf9018bd6ad6c30441859a231','monthly-kernel-hash')
for p in ROOT.rglob('*'):
    rel=p.relative_to(ROOT)
    if p.is_dir() and p.name in {'bin','obj','__pycache__','.pytest_cache'}: issues.append(f'generated-dir:{rel}')
    if p.is_file() and p.suffix.lower() in {'.dll','.pdb','.exe','.pyc'}: issues.append(f'compiled-or-cache-file:{rel}')
    if p.is_file() and p.suffix.lower() in {'.pdf','.docx'}: issues.append(f'licensed-document-in-source-release:{rel}')
if issues:
    print(f'FAIL phase7.15 clean release gate: {len(issues)} issue(s)')
    for x in issues[:160]: print(' -',x)
    raise SystemExit(1)
print('PASS phase7.15 clean release gate')
print(f'AT2025 files={n} tree_sha256={h}')
print('ISO13790 primary equation/table census=153/35; source issue ISO13790-SRC-001 classified')
