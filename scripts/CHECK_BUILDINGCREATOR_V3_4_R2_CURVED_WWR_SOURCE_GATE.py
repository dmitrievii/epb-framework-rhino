#!/usr/bin/env python3
"""V3.4R2 curved WWR source gate; keeps every earlier qualification untouched."""
from __future__ import annotations
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OLD = ROOT / 'specification/phase7_23/visualization_v3_4_partitioned_export_source_locked.json'
NEW = ROOT / 'specification/phase7_23/buildingcreator_v3_4r2_curved_wwr_mask_source_locked.json'
prior = json.loads(OLD.read_text(encoding='utf-8'))
lock = json.loads(NEW.read_text(encoding='utf-8'))
assert lock['previousSourceCsFingerprintSha256'] == prior['sourceCsFingerprintSha256']
assert len(lock['approvedModifiedFiles']) == 1
approved = lock['approvedModifiedFiles'][0]
assert approved['path'] == 'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs'
source = (ROOT / approved['path']).read_text(encoding='utf-8')
assert 'x.HostBoundaryId == facade.Id && x.Manual &&' in source
assert 'blockers.Add(patch.PreviewGeometry)' not in source
assert 'BC_WINDOW_MASK_CAPACITY_SHORTFALL' in source
assert 'BC_WINDOW_ZONE_ALLOCATION_MISMATCH' in source
assert 'strictCurvedMask' in source
assert 'WindowAuthoringMath.MissingFacadeWwrArea' in source
assert hashlib.sha256((ROOT / approved['path']).read_bytes()).hexdigest() == approved['qualifiedSha256']
cs = sorted((p.relative_to(ROOT).as_posix(), p) for p in (ROOT/'src').rglob('*.cs')
            if not any(x in ('obj','bin') for x in p.relative_to(ROOT).parts))
assert len(cs) == lock['sourceCsFileCount']
roster = ''.join(f'{relative}\t{hashlib.sha256(p.read_bytes()).hexdigest()}\n'
                 for relative,p in cs)
assert hashlib.sha256(roster.encode('utf-8')).hexdigest() == lock['sourceCsFingerprintSha256']
print('V3.4R2 CURVED-WWR SOURCE LOCK PASS:',len(cs),'C# files; only reviewed geometry fix')
