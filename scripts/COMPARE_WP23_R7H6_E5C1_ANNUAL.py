#!/usr/bin/env python3
"""Compare matched annual results, allowing only named provenance IDs to differ."""
import argparse, json, zipfile, hashlib
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('root',type=Path);p.add_argument('output',type=Path);a=p.parse_args();out={}
for label,case in [('pump','pump'),('dhw','dhw'),('phase','e4e3d4-phase')]:
    r=a.root/(label+'-reference');s=a.root/(label+'-auto');q={}
    if not ((r/(case+'.json')).exists() and (s/(case+'.json')).exists()):out[label]={'status':'NOT_COMPLETE'};continue
    x=json.loads((r/(case+'.json')).read_text());y=json.loads((s/(case+'.json')).read_text()); q['summary_reference']=x;q['summary_auto']=y
    ignored={'Seconds','PeakWorkingSetBytes'};q['summary_differences']=[k for k in sorted(x.keys()|y.keys()) if k not in ignored and x.get(k)!=y.get(k)]
    with zipfile.ZipFile(r/(case+'.physical.zip')) as z,zipfile.ZipFile(s/(case+'.physical.zip')) as w:
        m=json.loads(z.read('manifest.json'));n=json.loads(w.read('manifest.json')); ids={n[k].encode():m[k].encode() for k in ('snapshotFingerprint','executionFingerprint','acceptedEvidenceFingerprint') if m[k]!=n[k]}
        q['reference_only']=sorted(set(z.namelist())-set(w.namelist()));q['auto_only']=sorted(set(w.namelist())-set(z.namelist()));q['byte_identical']=[];q['provenance_only']=[];q['unresolved_differences']=[]
        for name in sorted(set(z.namelist())&set(w.namelist())):
            b=z.read(name);c=w.read(name)
            if b==c:q['byte_identical'].append(name);continue
            if name.endswith(('.json','.jsonl','.csv')):
                for auto,ref in ids.items():c=c.replace(auto,ref)
            if b==c:q['provenance_only'].append(name)
            else:q['unresolved_differences'].append(name)
        q['resource']=json.loads(w.read('resource-admission.json'));q['manifest_reference']=m;q['manifest_auto']=n
    q['status']='PASS' if x.get('Status')==y.get('Status')=='PASS' and not q['summary_differences'] and not q['reference_only'] and q['auto_only']==['resource-admission.json'] and not q['unresolved_differences'] else 'REVIEW';out[label]=q
    print(label,q['status'],len(q['byte_identical']),len(q['provenance_only']),q['unresolved_differences'],q['summary_differences'])
a.output.write_text(json.dumps(out,indent=2))
