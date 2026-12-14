#!/usr/bin/env python3
"""WP-23 R4 Batch B source/API and compatibility-verification gate.
No .NET execution or semantic/compiler qualification is claimed by this gate.
"""
import argparse,csv,hashlib,json,re,sys,zipfile
from pathlib import Path

def digest(data):return hashlib.sha256(data).hexdigest()
def read(s):return s.decode('utf-8-sig')

def signatures(c):
    out=[]
    for m in re.finditer(r'(?m)^\s*public static\s+(?!class)(.+?)\s+(\w+)\s*\(',c):
        ret=m.group(1).strip(); name=m.group(2);k=m.end()-1;depth=0
        for q in range(k,len(c)):
            if c[q]=='(':depth+=1
            if c[q]==')':
                depth-=1
                if depth==0:break
        else:raise AssertionError('unbalanced '+name)
        out.append((name,re.sub(r'\s+','',ret),re.sub(r'\s+','',c[k:q+1])))
    return sorted(out)

def get_class(s,name):
    marker='public static class '+name
    assert s.count(marker)==1, name
    return s[s.index(marker):].strip()

def main():
    ap=argparse.ArgumentParser(); ap.add_argument('--source',required=True); ap.add_argument('--baseline',required=True);ap.add_argument('--output');a=ap.parse_args()
    src=Path(a.source); basezip=zipfile.ZipFile(a.baseline)
    names=set(basezip.namelist()); current={str(x.relative_to(src)).replace('\\','/'):x for x in src.rglob('*') if x.is_file() and '.git' not in x.parts}
    table=json.loads((src/'tools/wp23_public_facades/migration_map.json').read_text())['migrations']
    checks=[]
    def check(flag,label):
        checks.append({'name':label,'pass':bool(flag)})
        if not flag: raise AssertionError(label)
    files_changed=set()
    for c in table:
        old=c['old'];new=c['new'];f=c['legacy_file'];g=c['canonical_file']
        before=read(basezip.read(f)); after=read(current[f].read_bytes());canon=read(current[g].read_bytes())
        check(digest(before.encode())==c['old_source_sha256'],old+':baseline-manifest')
        check(digest(current[f].read_bytes())==c['legacy_source_sha256'],old+':facade-manifest')
        check(digest(current[g].read_bytes())==c['canonical_source_sha256'],old+':canonical-manifest')
        expected=get_class(before,old).replace('public static class '+old,'public static class '+new,1)
        actual=get_class(canon,new)
        check(expected==actual,old+':byte-equivalent-method-implementation')
        check(signatures(get_class(before,old))==signatures(get_class(after,old)),old+':public-method-surface')
        check(signatures(get_class(before,old))==signatures(get_class(canon,new)),old+':canonical-method-surface')
        check(before.count('public sealed record EawGenerationCapacityEnvelope')==after.count('public sealed record EawGenerationCapacityEnvelope'),old+':capacity-record-not-moved')
        check(before.count('public sealed record EawMonthlyGenerationAllocation')==after.count('public sealed record EawMonthlyGenerationAllocation'),old+':monthly-record-not-moved')
        check('namespace '+c['namespace']+';' in canon,old+':canonical-namespace')
        for m in c['methods']:
            check(f'{c["namespace"]}.{new}.{m}(' in after,old+':forward-'+m)
        for const in c['constants']:
            check(f'{c["namespace"]}.{new}.{const};' in after,old+':const-'+const)
        # Legacy no-body facade: only expression-body methods and consts after the class declaration.
        check('return ' not in get_class(after,old) and 'throw ' not in get_class(after,old),old+':no-second-physical-implementation')
        files_changed.update((f,g))
    # Only four previously selected internal runtime call sites were modified.
    rewrites={
      'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/PhysicalSystemLibraryRuntime.cs':('StageGSystemSetIdentity.','global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.'),
      'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs':('StageGSystemSetIdentity.','global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.SystemSetIdentity.'),
      'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/StaticPhysicalSystemResolver.cs':('StageGHeatGenerationCapacityResolver.','global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.GeneratorCapacityEnvelopeResolver.'),
      'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs':('StageGEn15316Part48NativeHourlyRuntime.','global::IVANCALC.Eaw.Grasshopper.Runtime.Coupling.En15316Part48HourlyGenerationAdapter.')
    }
    for f,(old,new) in rewrites.items():
        before=read(basezip.read(f)); after=read(current[f].read_bytes())
        check(old in before and before.replace(old,new)==after,f+':only-direct-call-redirection')
        files_changed.add(f)
    for f in names:
        if f in files_changed:continue
        if f.startswith('src/') or f.endswith(('.csproj','.sln','.json')):
            check(f in current and digest(basezip.read(f))==digest(current[f].read_bytes()),f+':unchanged')
    for f in files_changed:
        if f in names:
            check(f in current,f+':original-compatibility-type-preserved')
    guid_files=[f for f in names if f.endswith('.cs') and 'ComponentGuid' in read(basezip.read(f))]
    for f in guid_files:
        check(f in current and basezip.read(f)==current[f].read_bytes(),f+':ComponentGuid-exact')
    passed=sum(c['pass'] for c in checks)
    data={'status':'STATIC_PASS_ONLY','dotnet_build':'NOT_RUN','runtime_parity':'NOT_RUN',
          'baseline':Path(a.baseline).name,'migrated_public_classes':len(table),
          'migrated_public_methods':sum(len(c['methods']) for c in table),
          'legacy_facades':len(table),'rewritten_internal_call_sites':len(rewrites),
          'checks':passed,'failed':len(checks)-passed,
          'legacy_and_canonical_methods_exact_source_equivalence':True,
          'GH_component_guid_source_files_unchanged':len(guid_files)}
    if a.output:Path(a.output).write_text(json.dumps(data,indent=2)+'\n')
    print(json.dumps(data,indent=2))

if __name__=='__main__':
    try: main()
    except Exception as e:
        print('WP23-R4B STATIC GATE FAIL',str(e),file=sys.stderr);sys.exit(1)
