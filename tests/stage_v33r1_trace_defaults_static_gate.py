"""Version-specific source + Trace Settings default regression for V3.3R1."""
from pathlib import Path
import hashlib,json,re
root=Path(__file__).resolve().parent.parent
rel='src/IVANCALC.Eaw.Grasshopper/Components/Results/HourlyTraceComponents.cs'
source=(root/rel).read_text()
q=json.loads((root/'specification/phase7_23/visualization_v3_3_r1_trace_defaults_source_locked.json').read_text())
prior=json.loads((root/'specification/phase7_23/visualization_v3_3_export_source_lineage_source_locked.json').read_text())
assert q['previousSourceCsFingerprintSha256']==prior['sourceCsFingerprintSha256']
assert q['sourceCsFileCount']==593
assert len(q['approvedModifiedFiles'])==1
assert q['approvedModifiedFiles'][0]['path']==rel
assert hashlib.sha256((root/rel).read_bytes()).hexdigest()==q['approvedModifiedFiles'][0]['qualifiedSha256']
cs=sorted((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs') if 'obj' not in p.parts and 'bin' not in p.parts)
body=''.join(f'{n}\t{hashlib.sha256(p.read_bytes()).hexdigest()}\n' for n,p in cs)
assert len(cs)==q['sourceCsFileCount'] and hashlib.sha256(body.encode()).hexdigest()==q['sourceCsFingerprintSha256']
checks={
 'default -1 start': 'p.AddIntegerParameter("Start Step","Start","Optional first global solver step; -1 means beginning.",GH_ParamAccess.item,-1)' in source,
 'default -1 end': 'p.AddIntegerParameter("End Step","End","Optional last global solver step; -1 means end.",GH_ParamAccess.item,-1)' in source,
 'start optional': 'p[startStep].Optional=true' in source,
 'end optional': 'p[endStep].Optional=true' in source,
 'slot 4+5 preserved': 'da.GetData(4,ref start);da.GetData(5,ref end);' in source,
 'negative maps to unbounded': 'StartStep=start<0?null:start,EndStep=end<0?null:end' in source,
 'component GUID unchanged': '7d240f68-d195-4ae7-8d06-73669a559bb7' in source,
 'full-source fingerprint': True,
 'historical qualification preserved': True,
}
for k,v in checks.items():
 print(('PASS' if v else 'FAIL')+' '+k)
assert all(checks.values())
print(f'V3.3R1 TRACE DEFAULTS STATIC GATE PASS {len(checks)}/{len(checks)}')
