#!/usr/bin/env python3
"""Batch E fail-closed exact source migration proof: python static_gate.py <qualified-D.zip> <E-dir> <proof.json>"""
from pathlib import Path
import zipfile,hashlib,json,sys,re,importlib.util
from api_lock import ALLOWED_CANONICAL
from legacy_migration_helpers import methods,decl_end
from migrate import impl

def sha(b):return hashlib.sha256(b).hexdigest()
def sha_map(root):
 return {str(p.relative_to(root)).replace('\\','/'):p.read_bytes() for p in root.rglob('*')
         if p.is_file() and not {'bin','obj','.git','.vs','__pycache__'}&set(p.relative_to(root).parts)
         and p.suffix!='.pyc'}

def verify(baseline,root):
 baseline=Path(baseline);root=Path(root)
 with zipfile.ZipFile(baseline) as z:old={i.filename:z.read(i.filename) for i in z.infolist() if not i.is_dir()}
 now=sha_map(root);r='src/IVANCALC.Eaw.Grasshopper/Runtime/'
 missing=sorted(set(old)-set(now));assert not missing,('removed D source files',missing[:10])
 changed=sorted(k for k in old.keys() & now.keys() if old[k]!=now[k]);added=sorted(set(now)-set(old))
 originals={r+legacy+'.cs' for legacy,*_ in impl.MAP}
 mapped={r+domain+'/'+canonical+'.cs' for legacy,domain,canonical,_,_ in impl.MAP}
 redirects={r+'En48HydronicStorageBridge.cs',
            r+'En15316C4StorageCouplingRuntime.cs',
            r+'HourlyStorageProductionRuntime.cs',
            r+'TankInTankDispatchRuntime.cs'}
 fixture='tests/IVANCALC.Eaw.Repair9.StoragePhysics.Tests/IVANCALC.Eaw.Repair9.StoragePhysics.Tests.csproj'
 assert set(changed)== originals|redirects|{fixture},('unexpected D changes',changed)
 assert {x for x in added if x.startswith('src/')}==mapped,('unapproved production additions',added)
 assert {x for x in added if x.startswith('tests/')}=={
  'tests/IVANCALC.Eaw.WP23R4E.ApiFreeze.Tests/Program.cs',
  'tests/IVANCALC.Eaw.WP23R4E.ApiFreeze.Tests/IVANCALC.Eaw.WP23R4E.ApiFreeze.Tests.csproj'
 },('unapproved test additions',added)
 # Existing test standalone source-compile fixture adds exactly one new Compile include.
 original=old[fixture].decode();new=now[fixture].decode()
 assert '<Compile Include="../../src/IVANCALC.Eaw.Grasshopper/Runtime/Storage/PhysicalStorageRuntime.cs"' in original
 assert 'Storage/HomogeneousWaterStoragePhysicalModel.cs"' in new
 assert original.replace(' <ItemGroup><Compile Include="../../src/IVANCALC.Eaw.Grasshopper/Runtime/Storage/PhysicalStorageRuntime.cs" Link="PhysicalStorageRuntime.cs" /></ItemGroup>',
 ''' <ItemGroup>
  <Compile Include="../../src/IVANCALC.Eaw.Grasshopper/Runtime/Storage/PhysicalStorageRuntime.cs" Link="PhysicalStorageRuntime.cs" />
  <!-- Source-compile fixture: Batch E keeps the old DTO/facade and now also compiles its source-exact physical executor. -->
  <Compile Include="../../src/IVANCALC.Eaw.Grasshopper/Runtime/Storage/HomogeneousWaterStoragePhysicalModel.cs" Link="HomogeneousWaterStoragePhysicalModel.cs" />
 </ItemGroup>''')==new,'fixture change not precisely authorized'
 # No preexisting .csproj/sln/project metadata except precisely approved standalone test fixture changed.
 assert not [q for q in changed if q.endswith(('.csproj','.sln')) and q!=fixture]
 # Nested DTO bytes and body/signature bytes preserved. Extract a separate embedded DTO for every original.
 bodies=[];dtos=[];constants=[]
 for legacy,domain,canonical,nested,api in impl.MAP:
  b=old[r+legacy+'.cs'].decode();fac=now[r+legacy+'.cs'].decode();core=now[r+domain+'/'+canonical+'.cs'].decode()
  bm={x[0]:x for x in methods(b,api)};cm={x[0]:x for x in methods(core,api)}
  assert set(bm)==set(api)==set(cm),(legacy,'public method surface drift')
  for method in api:
   x,y=bm[method],cm[method]
   assert x[6]==y[6] and x[7]==y[7],('physical body/signature drift',legacy,method)
   assert x[6] in fac and 'global::IVANCALC.Eaw.Grasshopper.Runtime.'+domain+'.'+canonical+'.'+method+'(' in fac,('forwarding drift',legacy,method)
   bodies.append({'legacy':legacy+'.'+method,'canonical':canonical+'.'+method,'body_sha256':sha(x[7].encode()),'source_exact':True})
  for name in nested:
   pat=r'(?m)^    public (?:sealed record|enum) '+re.escape(name)+r'\b'
   m=re.search(pat,b);n=re.search(pat,fac)
   assert m and n,('nested DTO disappeared',legacy,name)
   assert b[m.start():decl_end(b,m.start())]==fac[n.start():decl_end(fac,n.start())],('DTO changed',legacy,name)
   dtos.append(legacy+'.'+name)
  for match in re.finditer(r'(?m)^    public const\s+[\s\S]*?;',b):
   value=match.group();assert value in fac and value in core,('constant modified',legacy)
   constants.append(legacy)
 for f in redirects:
  exact=old[f].decode()
  for legacy,domain,canonical,_,api in impl.MAP:
   for meth in api:
    exact=re.sub(r'\b'+re.escape(legacy)+r'\.'+re.escape(meth)+r'(?=\s*\()',
             'global::IVANCALC.Eaw.Grasshopper.Runtime.'+domain+'.'+canonical+'.'+meth,exact)
  assert exact.encode()==now[f],('non-redirect modification in caller',f)
 # No changes to persisted data, GH components, assembly versions, public original tests.
 gh_src=[k for k,v in old.items() if k.endswith('.cs') and b'ComponentGuid' in v]
 assert len(gh_src)==60 and not (set(gh_src)&set(changed)),'GH owner changed'
 assert not [k for k in changed if '/Goo/' in k or '/Serialization/' in k], 'DTO/Goo/wire changes'
 assert not [k for k in changed if '/Program.cs' in k],'old executable test code changed'
 return {'status':'PASS_EXACT_SOURCE_MIGRATION','baseline_d_sha256':sha(baseline.read_bytes()),
  'baseline_files':len(old),'candidate_files':len(now),'changed_existing_files':changed,
  'new_production_files':sorted(mapped),'new_files_count':len(added),'migrated_families':len(impl.MAP),
  'source_exact_public_methods':len(bodies),'public_methods':bodies,
  'legacy_nested_dto_unchanged':len(dtos),'dto_names':dtos,
  'public_constants_preserved':len(constants),'grasshopper_owner_source_files_unchanged':len(gh_src),
  'existing_tests_changed_only_standalone_compile_fixture':True,
  'numeric_equivalence_requires_runtime_test':True,'native_rhino_qualification':False}

if __name__=='__main__':
 if len(sys.argv)!=4:raise SystemExit(__doc__)
 proof=verify(sys.argv[1],sys.argv[2]);Path(sys.argv[3]).write_text(json.dumps(proof,indent=2)+'\n')
 print('WP23-R4E STATIC PROVENANCE PASS',proof['source_exact_public_methods'],'method bodies;',proof['legacy_nested_dto_unchanged'],'DTOs; changes',len(proof['changed_existing_files']))
