#!/usr/bin/env python3
"""Fail-closed Batch D source provenance, persistence and API gate.
Usage: python static_gate.py <Batch-C ZIP> <Batch-D DIR> <proof.json>
"""
from pathlib import Path
from collections import Counter
import sys, zipfile, hashlib, json, re
from migrate import MAP, NS, decl_end, methods

def sha(x):return hashlib.sha256(x).hexdigest()
def clean(s):return re.sub(r'\s+','',s)
def api_headers(t,names):
    result=methods(t,names)
    return {m[0]:clean(m[6]) for m in result}
def extract_dto(t,name):
    ms=list(re.finditer(r'(?m)^    public (?:sealed record|enum) '+re.escape(name)+r'\b',t))
    if len(ms)!=1:raise AssertionError('DTO missing or duplicate: '+name)
    s=ms[0].start();return t[s:decl_end(t,s)]
def verify(zippath,root):
    root=Path(root);z=zipfile.ZipFile(zippath)
    names=set(z.namelist())
    old={q:z.read(q) for q in names}
    cur={str(p.relative_to(root)).replace('\\','/'):p.read_bytes() for p in root.rglob('*') if p.is_file() and '/bin/' not in str(p) and '/obj/' not in str(p) and '__pycache__' not in str(p) and p.suffix!='.pyc'}
    changed=sorted(q for q in names&cur.keys() if old[q]!=cur[q])
    new=sorted(cur.keys()-names);deleted=sorted(names-cur.keys())
    allowed=set()
    r='src/IVANCALC.Eaw.Grasshopper/Runtime/'
    for legacy,domain,canon,dtos,api in MAP:allowed.add(r+legacy+'.cs')
    for legacy,domain,canon,dtos,api in MAP:
        if r+domain+'/'+canon+'.cs' not in new:raise AssertionError('canonical implementation missing')
    # Exact redirected caller set is frozen by the SHA-qualified migration log.
    permit={'SolarStorageTransactionRuntime.cs','UnifiedStorageLedgerRuntime.cs',
            'BuildingEnergyCalculationCoordinator.cs','En15316Part2MonthlyHeatingRuntime.cs',
            'En15316Part42HeatPumpContractRuntime.cs','HourlyGenerationProductionRuntime.cs',
            'SharedThermalGeneration.cs'}
    # An explicit, reviewed allowlist. The original/rewritten bytes must be a pure static call redirect.
    for q in changed:
        if q not in allowed and q not in {r+x for x in permit}:
            raise AssertionError('unapproved historical source modification: '+q)
    # Allowed changed caller files must be EXACTLY the deterministic canonical redirects;
    # no unrelated physical statement may change in an allowlisted source file.
    for q in changed:
        if q in allowed:continue
        exact=old[q].decode()
        for legacy,domain,canonical,dtos,api in MAP:
            for meth in api:
                exact=re.sub(r'\b'+re.escape(legacy)+r'\.'+re.escape(meth)+r'(?=\s*\()',
                    'global::'+NS+'.'+domain+'.'+canonical+'.'+meth,exact)
        if q.endswith(('UnifiedStorageLedgerRuntime.cs','SolarStorageTransactionRuntime.cs')):
            for meth in ('InitializeAtSetPoint','StoredEnergy','Step'):
                exact=re.sub(r'\bTank\.'+meth+r'(?=\s*\()',
                  'global::'+NS+'.Storage.En15316ThermalStorageModel.'+meth,exact)
        if exact.encode()!=cur[q]:raise AssertionError('caller changed beyond exact redirect: '+q)
    if deleted:raise AssertionError('deleted baseline file(s): '+str(deleted[:5]))
    if any(q.startswith('src/') and q not in {r+d+'/'+n+'.cs' for _,d,n,_,_ in MAP} for q in new):
        raise AssertionError('unapproved new production source')
    if any(q.startswith('tests/') and not q.startswith('tests/IVANCALC.Eaw.WP23R4D.Compatibility.Tests/') for q in new):
        raise AssertionError('unapproved modification to legacy regression test projects')
    # Public methods and individual source bodies exact for every migrated family.
    public=[];dto_frozen=[];constants=[]
    for legacy,domain,canonical,dtos,api in MAP:
        orig=old[r+legacy+'.cs'].decode();fac=cur[r+legacy+'.cs'].decode();core=cur[r+domain+'/'+canonical+'.cs'].decode()
        original_m=methods(orig,api);canonical_m=methods(core,api)
        a={m[0]:m for m in original_m};b={m[0]:m for m in canonical_m}
        if set(a)!=set(api) or set(b)!=set(api):raise AssertionError('canonical method set mismatch')
        for method in api:
            if a[method][6]!=b[method][6] or a[method][7]!=b[method][7]:
                raise AssertionError('non-exact physical equation/source body: '+legacy+'.'+method)
            expected='global::'+NS+'.'+domain+'.'+canonical+'.'+method+'('
            if expected not in fac:raise AssertionError('facade missing delegate: '+method)
            if fac.count(a[method][6])!=1:raise AssertionError('legacy public signature changed: '+legacy+'.'+method)
            public.append({'class':legacy,'method':method,'signature_sha256':sha(a[method][6].encode()),
                           'body_sha256':sha(a[method][7].encode()),'source_exact':True})
        for name in dtos:
            dto=extract_dto(orig,name)
            if dto!=extract_dto(fac,name):raise AssertionError('DTO bytes changed: '+legacy+'.'+name)
            dto_frozen.append(legacy+'.'+name)
        # All original source-owned public consts preserved in both sources.
        orig_constants=[x.group() for x in re.finditer(r'(?m)^    public const\s+[\s\S]*?;',orig)]
        for c in orig_constants:
            if c not in fac or c not in core:raise AssertionError('public constant lost')
            constants.append(legacy)
    # The component definitions are source-exact, including GH GUIDs and ports.
    guid_files=[q for q in names if q.endswith('.cs') and b'ComponentGuid' in old[q]]
    if any(q in changed for q in guid_files):raise AssertionError('Grasshopper component source changed')
    if len(guid_files)!=60:raise AssertionError('GH owner file inventory mismatch: '+str(len(guid_files)))
    frozen_gws=[q for q in names if q.startswith('src/IVANCALC.Eaw.Grasshopper/Goo/')]
    if any(q in changed for q in frozen_gws):raise AssertionError('Goo DTO/serialization code changed')
    frozen_projects=[q for q in names if q.endswith(('.csproj','.sln'))]
    if any(q in changed for q in frozen_projects):raise AssertionError('existing project file modified')
    baseline_test_files=[q for q in names if q.startswith('tests/')]
    if any(q in changed for q in baseline_test_files):raise AssertionError('existing test changed')
    # Source method body moved unchanged. Original literals retained by new core or facade.
    for legacy,domain,canonical,_,_ in MAP:
        s=old[r+legacy+'.cs'].decode();merged=(cur[r+domain+'/'+canonical+'.cs']+cur[r+legacy+'.cs']).decode()
        a=Counter(re.findall(r'"(?:\\.|[^"\\])*"',s));b=Counter(re.findall(r'"(?:\\.|[^"\\])*"',merged))
        if a-b:raise AssertionError('original quoted source string lost: '+legacy)
    # Prove exact historical preimage list for every changed source.
    preimage=[{'file':q,'batch_c_sha256':sha(old[q]),'batch_d_sha256':sha(cur[q])} for q in changed]
    if not all(q.startswith('tools/wp23_batch_d/') or q.startswith('tests/IVANCALC.Eaw.WP23R4D.') or
               q.startswith('WP23_R4D_') or q in {r+d+'/'+n+'.cs' for _,d,n,_,_ in MAP} for q in new):
         raise AssertionError('unapproved files added: '+str(new[:10]))
    return {'status':'PASS','baseline_zip_sha256':sha(Path(zippath).read_bytes()),
            'baseline_file_count':len(names),'candidate_file_count':len(cur),
            'historical_files_changed':len(changed),'historical_files_deleted':len(deleted),
            'new_files':new,'source_preimages':preimage,'migrated_families':len(MAP),
            'physical_public_method_bodies_source_exact':len(public),'method_proof':public,
            'legacy_dto_enum_names_and_contents_source_exact':len(dto_frozen),
            'frozen_nested_types':dto_frozen,'public_constants_dual_present':len(constants),
            'gh_guid_and_port_source_files_exact':len(guid_files),
            'frozen_goo_files_exact':len(frozen_gws),'existing_projects_exact':len(frozen_projects),
            'existing_test_files_exact':len(baseline_test_files),
            'verified_scope':'source/API/GH/serialization source preservation; native .gh load and binary downstream test excluded'}
if __name__=='__main__':
    if len(sys.argv)!=4:raise SystemExit(__doc__)
    try:
        info=verify(sys.argv[1],sys.argv[2]);Path(sys.argv[3]).write_text(json.dumps(info,indent=2)+'\n')
        print('WP23 R4D STATIC GATE PASS: ',info['historical_files_changed'],'historical changes,',info['physical_public_method_bodies_source_exact'],'exact method bodies,',info['legacy_dto_enum_names_and_contents_source_exact'],'DTO/enum preserved,',info['gh_guid_and_port_source_files_exact'],'GH source files frozen')
    except Exception as ex:
        print('WP23 R4D STATIC GATE FAIL:',ex,file=sys.stderr);sys.exit(1)
