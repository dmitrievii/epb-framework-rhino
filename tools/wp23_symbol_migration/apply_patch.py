#!/usr/bin/env python3
"""Apply WP23 R4 patch to a *clean R3.1 source directory* with strict preimage SHA checks.
Usage: python apply_patch.py WP23_R4_PATCH_OVER_R31_20261118.zip /path/to/clean_R31
"""
from pathlib import Path, PurePosixPath
import zipfile,hashlib,json,sys
if len(sys.argv)!=3:sys.exit('usage: apply_patch.py <patch.zip> <R31_source_directory>')
patch=Path(sys.argv[1]);dest=Path(sys.argv[2]).resolve()
with zipfile.ZipFile(patch) as z:
 zmanifest=z.read('__WP23_R4_PATCH_MANIFEST.json')
 meta=json.loads(zmanifest)
 data={p:z.read(p) for p in meta['upserted_files']}
# Preflight ALL old hashes before writing any files.
for entry in meta['preimages']:
 path=PurePosixPath(entry['path'])
 if path.is_absolute() or '..' in path.parts:sys.exit('Unsafe path '+str(path))
 target=dest/str(path)
 if entry['sha256_before'] is None:
  if target.exists():sys.exit('New path already exists: '+str(path))
 elif not target.is_file() or hashlib.sha256(target.read_bytes()).hexdigest()!=entry['sha256_before']:
  sys.exit('Baseline source mismatch: '+str(path))
for entry in meta['deleted_files']:
 (dest/entry['path']).unlink()
for path,data_bytes in data.items():
 target=dest/path;target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(data_bytes)
# The manifest is self-descriptive and is delivered in the full source ZIP too.
(dest/'WP23_R4_RELEASE_MANIFEST_20261118.json').write_bytes(zmanifest)
print('WP23 R4 patch applied:',len(data),'upserts,',len(meta['deleted_files']),'deletes; preimage checks PASS')
