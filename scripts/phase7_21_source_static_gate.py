#!/usr/bin/env python3
from pathlib import Path
import csv, hashlib, sys

ROOT = Path(__file__).resolve().parents[1]
RELEASE = '0.7.21-alpha.1-phase7.21-hourly-full-workflow-architecture-rebase'
issues=[]

def req(ok,msg):
    if not ok: issues.append(msg)
def text(rel):
    p=ROOT/rel
    req(p.is_file(),f'missing:{rel}')
    return p.read_text(encoding='utf-8') if p.is_file() else ''
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def tree_hash(d):
    fs=[p for p in d.rglob('*') if p.is_file() and not any(x in {'bin','obj','__pycache__','.pytest_cache'} for x in p.relative_to(d).parts)]
    h=hashlib.sha256()
    for p in sorted(fs,key=lambda x:x.relative_to(d).as_posix()):
        h.update(p.relative_to(d).as_posix().encode()+b'\0'+sha(p).encode()+b'\n')
    return len(fs),h.hexdigest()

props=text('Directory.Build.props')
gh=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
workflow=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')
ctx=text('src/IVANCALC.Eaw.Grasshopper/Components/Building/ClimateAndBuildingContextComponents.cs')
cold=text('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')

req('<VersionPrefix>0.7.21</VersionPrefix>' in props,'version-prefix')
req('<VersionSuffix>alpha.1-phase7.21-hourly-full-workflow-architecture-rebase</VersionSuffix>' in props,'version-suffix')
req('<Version>0.7.21-alpha.1</Version>' in gh,'gh-version')
req(RELEASE in gh,'gh-release')
req('IVANCALC.Eaw-0.7.21-alpha.1-phase7.21-hourly-full-workflow-architecture-rebase-rhino8-net8.gha' in gh,'gha-distribution-name')

for rel in [
    'src/IVANCALC.Eaw.BuildingIntegration/Envelope/ConstructionAssignment.cs',
    'src/IVANCALC.Eaw.BuildingIntegration/Envelope/GroundAudit.cs',
    'src/IVANCALC.Eaw.Grasshopper/Components/Building/ClimateAndBuildingContextComponents.cs',
    'tests/IVANCALC.Eaw.Grasshopper.Phase721.HourlyFullWorkflow.Tests/IVANCALC.Eaw.Grasshopper.Phase721.HourlyFullWorkflow.Tests.csproj',
    'tests/IVANCALC.Eaw.Grasshopper.Phase721.HourlyFullWorkflow.Tests/Program.cs',
]: req((ROOT/rel).is_file(),f'phase721-file:{rel}')

for marker in ['CreateHourlyFull(', 'HourlyFullComponentCount = 22', '"Hourly Full"']:
    req(marker in workflow,f'hourly-full-marker:{marker}')
for marker in ['class ClimateComponent','class UseContextComponent','class SoilComponent','class GroundEdgeInsulationComponent','class GroundOverrideComponent','class ConstructionAssignmentComponent','class GroundAuditComponent']:
    req(marker in ctx,f'component-marker:{marker}')
req('const int expectedComponentCount = 57 + 25;' in cold,'monolithic-component-oracle')

n,h=tree_hash(ROOT/'src/IVANCALC.Eaw.Normative.At2025')
req((n,h)==(130,'774ee722acdb5853b0ddc1feeca9e509ac702d3f58e62d8d741a58a0e705c8fa'),f'at2025:{n}:{h}')
p3n,p3h=tree_hash(ROOT/'src/EPB/Standards/ISO/ISO_52016_3/python_reference/standard_package')
req((p3n,p3h)==(81,'b7cf5775738a51ef964f78951ca5ab1ae02d7a5bc8a6baf4731425925833541f'),f'frozen-p3:{p3n}:{p3h}')
p1n,p1h=tree_hash(ROOT/'src/EPB/Standards/ISO/ISO_52016_1/python_reference/standard_package')
req((p1n,p1h)==(474,'9e12dfe6a0ea1ff1900354c0843bb9a802fec44948d0366fde3bc959e23886f8'),f'frozen-p1:{p1n}:{p1h}')
monthly=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016MonthlyBalanceKernel.cs'
req(sha(monthly)=='0b98f96843bf2ad5a15841e26b71f549c38e19cbf9018bd6ad6c30441859a231','monthly-kernel-hash')

# Continuity against the previous immutable Phase-7.20 inventory. The old inventory excludes itself.
old_inv=ROOT/'PACKAGE_INVENTORY_PHASE7_20.csv'
req(old_inv.is_file(),'phase720-inventory')
changed=[]; missing=[]; same=0
expected_changed={
    'Directory.Build.props',
    'IVANCALC.Eaw.sln',
    'src/IVANCALC.Eaw.BuildingIntegration/IVANCALC.Eaw.BuildingIntegration.csproj',
    'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs',
    'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj',
    'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawStandardControls.cs',
    'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs',
}
if old_inv.is_file():
    with old_inv.open(newline='',encoding='utf-8-sig') as f:
        r=csv.DictReader(f)
        for row in r:
            rel=row['relative_path']; p=ROOT/rel
            if not p.is_file(): missing.append(rel); continue
            if p.stat().st_size==int(row['size_bytes']) and sha(p)==row['sha256'].lower(): same+=1
            else: changed.append(rel)
    req(not missing,f'phase720-missing:{missing[:5]}')
    req(set(changed)==expected_changed,f'phase720-changed:{sorted(changed)}')
    req(same==2713,f'phase720-unchanged-count:{same}')

if issues:
    print('FAIL phase7.21 source static gate')
    for x in issues: print(' -',x)
    sys.exit(1)
print('PASS phase7.21 source static gate')
print('release='+RELEASE)
print(f'Phase7.20 inherited files unchanged={same}/2720; intentional inherited-path changes={len(changed)}')
print(f'frozen Part3 tree={p3n} files sha256={p3h}')
print(f'frozen Part1 tree={p1n} files sha256={p1h}')
print(f'AT2025 files={n} tree_sha256={h}')
print('monthly_kernel_sha256='+sha(monthly))
print('Hourly Full authored EAW components=22')
print('strict monolithic source oracle=82 concrete GH components')
