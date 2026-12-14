#!/usr/bin/env python3
from pathlib import Path
import re,json,csv,hashlib,shutil
import argparse
parser=argparse.ArgumentParser()
parser.add_argument('--source',required=True)
args=parser.parse_args()
root=Path(args.source)
runtime=root/'src/IVANCALC.Eaw.Grasshopper/Runtime'
config=[
 {'old':'StageGSystemSetIdentity','new':'SystemSetIdentity','domain':'Identity','methods':['FromLegacyName','FromSerialized','CreateProjectId'],'constants':['Default','SerializationVersion'],'summary':'Persistent System Set identity with legacy-name migration.'},
 {'old':'Stage6C6StorageIdentity','new':'PhysicalStorageIdentity','domain':'Identity','methods':['GetOrCreate','CreateNew','Validate'],'constants':[],'summary':'Stable storage equipment identity.'},
 {'old':'StageGHeatGenerationCapacityResolver','new':'GeneratorCapacityEnvelopeResolver','domain':'Generation','methods':['Resolve'],'constants':[],'summary':'Static generator nameplate and capacity envelope.'},
 {'old':'StageGUniversalMonthlyAllocationRuntime','new':'H5056HeatingEnergyAllocator','domain':'National','methods':['AllocateH5056HeatingOnly'],'constants':[],'summary':'H 5056 heating-only monthly energy allocation, not a generation or AC calculator.'},
 {'old':'StageGEn15316Part48NativeHourlyRuntime','new':'En15316Part48HourlyGenerationAdapter','domain':'Coupling','methods':['FromCalculate'],'constants':[],'summary':'Read-only EN 15316-4-8 native hourly output adapter.'},
]

def sha(v):return hashlib.sha256(v).hexdigest()
def read(p):return p.read_bytes().decode('utf-8-sig')
base=[]
for c in config:
  f=runtime/(c['old']+'.cs');assert f.exists(),f
  original=read(f)
  sig=f'public static class {c["old"]}'
  assert original.count(sig)==1,c
  assert original.rstrip().endswith('}'),c
  # All declared original API and body stay in canonical class, except a standalone, separately maintained DTO record.
  original_class=original[original.index(sig):].rstrip()+'\n'
  # Preserve exact class content; change symbol identifier in definition only
  canonical_class=original_class.replace(sig,f'public static class {c["new"]}',1)
  prefix=original[:original.index(sig)]
  # Preserve namespace, prelude and top-level records in original facade file.
  # Canonical implementation must not redefine top-level DTOs; remove only the known public record block.
  canonical_prelude=prefix
  if c['old']=='StageGHeatGenerationCapacityResolver':
    canonical_prelude=re.sub(r'public sealed record EawGenerationCapacityEnvelope\(.*?\);\s*', '',canonical_prelude,flags=re.S,count=1)
    assert 'public sealed record EawGenerationCapacityEnvelope' not in canonical_prelude
  elif c['old']=='StageGUniversalMonthlyAllocationRuntime':
    canonical_prelude=re.sub(r'public sealed record EawMonthlyGenerationAllocation\(.*?\);\s*', '',canonical_prelude,flags=re.S,count=1)
    assert 'public sealed record EawMonthlyGenerationAllocation' not in canonical_prelude
  canon_ns=f'IVANCALC.Eaw.Grasshopper.Runtime.{c["domain"]}'
  canonical_prelude=canonical_prelude.replace('namespace IVANCALC.Eaw.Grasshopper.Runtime;',f'namespace {canon_ns};\n\nusing IVANCALC.Eaw.Grasshopper.Runtime;',1)
  # Use a physical implementation name; original method bodies and exception text unchanged.
  canonical_text=canonical_prelude+canonical_class
  canondir=runtime/c['domain'];canondir.mkdir(parents=True,exist_ok=True)
  canonfile=canondir/(c['new']+'.cs');canonfile.write_text(canonical_text,encoding='utf-8')
  # old class wrapper, ensure exact public signatures (incl nullability, linebreaks)
  wrappers=[]
  if c['constants']:
    consts=re.findall(r'(?m)^\s*public const (\w+) (\w+) = (.*?);',original_class)
    assert sorted(x[1] for x in consts)==sorted(c['constants']),consts
    for typ,name,value in consts:
      wrappers.append(f'    public const {typ} {name} = global::{canon_ns}.{c["new"]}.{name};')
  for method in c['methods']:
    # Multi-line parameters. Precisely copy method header and parameter signature.
    m=re.search(r'(?m)^\s*public static\s+(.+?)\s+'+re.escape(method)+r'\s*\(',original_class)
    assert m, (c['old'],method)
    ret=m.group(1).strip()
    start=m.end()-1
    depth=0;end=None
    for i in range(start,len(original_class)):
      v=original_class[i]
      if v=='(':depth+=1
      elif v==')':
        depth-=1
        if depth==0:end=i;break
    assert end is not None
    params=original_class[start:end+1]
    # No default or attributed parameters in these five original API classes; fail if changed.
    assert '=' not in params and '[' not in params,(c['old'],method,params)
    pnames=[]
    chunks=[]; current=''; angle=0
    for letter in params[1:-1]:
      if letter=='<': angle+=1
      elif letter=='>': angle-=1
      if letter==',' and angle==0:
        chunks.append(current);current=''
      else: current+=letter
    chunks.append(current)
    assert angle==0
    for p in chunks:
      p=p.strip()
      if p:pnames.append(p.split()[-1])
    call=f'global::{canon_ns}.{c["new"]}.{method}('+', '.join(pnames)+')'
    wrappers.append('    public static '+ret+' '+method+params+'\n        => '+call+';')
  assert wrappers
  facade='''\n/// <summary>Binary-compatible legacy facade for existing EPB Rhino integrations.\n/// The domain implementation is the single calculation authority.\n/// Keep this name and signature for saved projects and external callers.</summary>\npublic static class '''+c['old']+'\n{\n'+'\n\n'.join(wrappers)+'\n}\n'
  f.write_text(prefix+facade,encoding='utf-8')
  c.update(legacy_file=str(f.relative_to(root)),canonical_file=str(canonfile.relative_to(root)),namespace=canon_ns,old_source_sha256=sha(original.encode()),legacy_source_sha256=sha(f.read_bytes()),canonical_source_sha256=sha(canonfile.read_bytes()),public_methods=len(c['methods']))
  base.append(c)
tools=root/'tools/wp23_public_facades';tools.mkdir(parents=True,exist_ok=True)
(tools/'migration_map.json').write_text(json.dumps({'baseline':'WP23_R4_BATCH_A_20261118','design':'source-preserving canonical moves; exact public legacy facade forwarding','migrations':base},ensure_ascii=False,indent=2)+'\n')
with (root/'WP23_R4B_PUBLIC_FACADE_MAP_20261118.csv').open('w',newline='') as w:
  cols=['old','new','namespace','domain','legacy_file','canonical_file','public_methods','old_source_sha256','legacy_source_sha256','canonical_source_sha256'];out=csv.DictWriter(w,cols);out.writeheader();out.writerows([{k:c[k] for k in cols} for c in base])
# Redirect only known internal call sites. Keep GH component usage of legacy ABI unchanged.
changes={
 'PhysicalSystemLibraryRuntime.cs':{'StageGSystemSetIdentity.':'global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.'},
 'ZoneAssignmentRuntime.cs':{'StageGSystemSetIdentity.':'global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.'},
 'StaticPhysicalSystemResolver.cs':{'StageGHeatGenerationCapacityResolver.':'global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.GeneratorCapacityEnvelopeResolver.'},
 'BuildingEnergyCalculationCoordinator.cs':{'StageGEn15316Part48NativeHourlyRuntime.':'global::IVANCALC.Eaw.Grasshopper.Runtime.Coupling.En15316Part48HourlyGenerationAdapter.'}
}
for f, pairs in changes.items():
 p=runtime/f;s=p.read_text(encoding='utf-8')
 for old,new in pairs.items():
  assert 1<=s.count(old)<=2,(f,old,s.count(old))
  s=s.replace(old,new)
 p.write_text(s,encoding='utf-8')
print('CREATED',len(base),'facades',sum(c['public_methods'] for c in base),'methods')
