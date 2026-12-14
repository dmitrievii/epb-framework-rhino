#!/usr/bin/env python3
from pathlib import Path
import csv, hashlib, sys
root=Path(__file__).resolve().parents[1]
errors=[]
def req(rel):
 p=root/rel
 if not p.exists(): errors.append('missing '+rel)
 return p
for rel in [
 'ARCHITECTURE_STAGE2_H5059.md','README.md','STATUS.md','STATUS_GHA.md','RELEASE_NOTES.md',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5059_1_2025/H5059LightingContracts.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5059_1_2025/H5059LightingCatalog.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5059_1_2025/H5059LightingCalculator.cs',
 'src/IVANCALC.Eaw.Orchestration/Contracts/EawLightingSystemDefinition.cs',
 'validation/H5059_2_2025/h5059-2-office-validation.json',
 'validation/H5059_2_2025/README.md',
 'tests/IVANCALC.Eaw.H5059.Validation.Tests/Program.cs',
 'scripts/static_h5059_stage2_audit.py','scripts/static_gha_stage2_audit.py','scripts/VALIDATE_H5059_LIGHTING.cmd',
 'artifacts/v0.6.0-alpha.2-stage2-static-verification.txt',
 'PACKAGE_INVENTORY_v0.6.0-alpha.2.csv','SHA256SUMS_v0.6.0-alpha.2.txt']:
 req(rel)
props=(root/'Directory.Build.props').read_text(encoding='utf-8')
ghp=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
build=(root/'scripts/BUILD_GHA.bat').read_text(encoding='utf-8')
if '<VersionSuffix>alpha.2</VersionSuffix>' not in props: errors.append('Directory.Build.props not alpha.2')
if '<Version>0.6.0-alpha.2</Version>' not in ghp: errors.append('GHA project not alpha.2')
if 'IVANCALC.Eaw-0.6.0-alpha.2-rhino8-net8.gha' not in ghp: errors.append('GHA distribution name mismatch')
if 'set "VERSION=0.6.0-alpha.2"' not in build: errors.append('BUILD_GHA version mismatch')
if any(p.name in {'bin','obj','__pycache__'} for p in root.rglob('*') if p.is_dir()): errors.append('generated build/cache directory present')
if any(p.suffix.lower() in {'.dll','.gha','.pdb','.pyc'} for p in root.rglob('*') if p.is_file()): errors.append('generated binary/cache file present')
# Verify inventory hashes, excluding inventory/checksum themselves by construction.
inv=root/'PACKAGE_INVENTORY_v0.6.0-alpha.2.csv'
if inv.exists():
 with inv.open(encoding='utf-8',newline='') as f:
  rows=list(csv.DictReader(f))
 for r in rows:
  p=root/r['path']
  if not p.exists(): errors.append('inventory missing '+r['path']); continue
  h=hashlib.sha256(p.read_bytes()).hexdigest()
  if h!=r['sha256']: errors.append('inventory hash mismatch '+r['path'])
  if p.stat().st_size!=int(r['bytes']): errors.append('inventory size mismatch '+r['path'])
# Check final verification says PASS.
ver=root/'artifacts/v0.6.0-alpha.2-stage2-static-verification.txt'
if ver.exists() and 'ALL SELECTED STAGE 2 STATIC / ORACLE / REGRESSION GATES PASS' not in ver.read_text(encoding='utf-8'):
 errors.append('stage2 verification final PASS marker missing')
if errors:
 print('STAGE 2 RELEASE AUDIT FAIL')
 for e in errors: print('FAIL | '+e)
 sys.exit(1)
print('STAGE 2 RELEASE AUDIT PASS')
print('inventory entries:',len(rows) if inv.exists() else 0)
print('release: v0.6.0-alpha.2')
print('runtime build status: not executed in this environment')
