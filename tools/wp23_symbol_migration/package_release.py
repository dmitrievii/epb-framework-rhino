#!/usr/bin/env python3
"""Deliver source-only full ZIP, strict deletion-aware patch and evidence ZIP."""
from pathlib import Path
import zipfile,json,hashlib,sys,os
root=Path(__file__).resolve().parents[2]
e=Path('/mnt/data/wp23_r4_evidence')
base=Path('/mnt/data/WP23_R31_FULL_SOURCE_CANDIDATE_20261118.zip')
full=Path('/mnt/data/WP23_R4_FULL_SOURCE_CANDIDATE_20261118.zip')
patch=Path('/mnt/data/WP23_R4_PATCH_OVER_R31_20261118.zip')
evidence=Path('/mnt/data/WP23_R4_RENAMING_EVIDENCE_20261118.zip')

hashbytes=lambda b:hashlib.sha256(b).hexdigest()
with zipfile.ZipFile(base) as old:
 originals={i.filename:old.read(i) for i in old.infolist() if not i.is_dir()}
initial=sorted(originals)
# Upsert only original source-set paths (no bin/obj), and new R4 source + contracts + tooling.
old_relative=set(originals)
candidate={}
for path,data in originals.items():
 p=root/path
 if p.is_file() and ('/obj/' not in path and '/bin/' not in path):candidate[path]=p.read_bytes()
 elif path.startswith('src/') and path.endswith('.cs') and not p.exists():continue
 else:candidate[path]=data
# New source files, bounded to src/tests and the audited WP23 R4 tooling.
for pattern in ['src/**/*.cs','tests/IVANCALC.Eaw.WP23R4.SymbolCompatibility.Tests/**/*.cs',
                'tests/IVANCALC.Eaw.WP23R4.SymbolCompatibility.Tests/*.csproj',
                'tools/wp23_symbol_migration/**/*.cs','tools/wp23_symbol_migration/**/*.csproj',
                'tools/wp23_symbol_migration/**/*.py','tools/wp23_symbol_migration/*.json',
                'WP23_R4_*.md','WP23_R4_*.csv','WP23_R4_*.json']:
 for p in root.glob(pattern):
  if not p.is_file():continue
  rel=p.relative_to(root).as_posix()
  if any(part in ('bin','obj','__pycache__') for part in p.parts):continue
  candidate[rel]=p.read_bytes()
# Binary & generated build data are never added from the worktree.
remove=sorted(set(originals)-set(candidate))
upsert=sorted(p for p,b in candidate.items() if p not in originals or originals[p]!=b)
for p in remove:
 if not (p.startswith('src/') and p.endswith('.cs')):
  raise RuntimeError('Unexpected deleted path: '+p)
preimages=[{'path':p,'sha256_before':hashbytes(originals[p]) if p in originals else None,'sha256_after':hashbytes(candidate[p])} for p in upsert]
deletes=[{'path':p,'sha256_before':hashbytes(originals[p])} for p in remove]
manifest={'schema':'wp23-r4-source-compatibility-patch-v1','source_baseline':base.name,
          'baseline_zip_sha256':hashbytes(base.read_bytes()),'upserted_files':upsert,'deleted_files':deletes,'preimages':preimages,
          'status':'BATCH_A_PARTIAL_PASS','source_only':True,'old_source_paths':len(originals),'new_source_paths':len(candidate)}
manifestdata=(json.dumps(manifest,indent=2)+'\n').encode()
candidate['WP23_R4_RELEASE_MANIFEST_20261118.json']=manifestdata
with zipfile.ZipFile(full,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
 for name in sorted(candidate):z.writestr(name,candidate[name])
with zipfile.ZipFile(patch,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=7) as z:
 z.writestr('__WP23_R4_PATCH_MANIFEST.json',manifestdata)
 z.writestr('apply_patch.py',(root/'tools/wp23_symbol_migration/apply_patch.py').read_bytes())
 for name in upsert:z.writestr(name,candidate[name])
# Include bounded user-readable evidence, not huge scratch outputs.
evidence_inputs=['WP23_R4_IDENTIFIER_REWRITE.json','WP23_R4_COMPATIBILITY_GATE.json',
 'R4_COMPAT.log','R31_TRANSACTION.log','R31_ANNUAL.log','STAGE_J4.log',
 'build_release.log','negative_gate_tests.log','provenance.log',
 'lineage/WP23_R3_PROVENANCE_MIGRATION.csv','lineage/WP23_R3_PROVENANCE_STATUS.json']
with zipfile.ZipFile(evidence,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=7) as z:
 for rel in evidence_inputs:
  f=e/rel
  if not f.is_file():raise RuntimeError('Missing evidence '+str(f))
  z.write(f,arcname=rel)
 for rel in ['WP23_R4_AUDIT_REPORT_20261118.md','WP23_R4_RENAME_MAP_20261118.csv',
             'WP23_R4_TEST_MATRIX_20261118.csv','WP23_R4_GAP_REGISTER_20261118.csv']:
  z.write(root/rel,arcname=rel)
 z.writestr('WP23_R4_RELEASE_MANIFEST_20261118.json',manifestdata)
for item in [full,patch,evidence]:
 with zipfile.ZipFile(item) as z:
  corrupt=z.testzip()
  if corrupt:raise RuntimeError('CRC failed '+str(item)+':'+corrupt)
 print(item.name,item.stat().st_size,'bytes','CRC PASS', 'SHA256',hashbytes(item.read_bytes()))
print('R4 source',len(candidate),'files; changed',len(upsert),'removed old internal files',len(remove),'new',len([p for p in upsert if p not in originals]))
print('DELETED:',remove)
