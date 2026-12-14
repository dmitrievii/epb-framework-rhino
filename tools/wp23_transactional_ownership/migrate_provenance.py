#!/usr/bin/env python3
"""Forward-only provenance migration; never rewrites historical R1/R2 snapshots."""
from pathlib import Path
import json,hashlib,csv,copy,sys
ROOT=Path(__file__).resolve().parents[2]
def archived(relative):
    relocated=ROOT/'reports/archive/wp23/r0-r5'/relative
    return relocated if relocated.is_file() else ROOT/relative
OUT=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else ROOT/'artifacts/wp23/R3'
OUT.mkdir(parents=True,exist_ok=True)
D=json.loads(archived('WP23_R1_OUTPUT/WP23_R1_CANONICAL_DICTIONARY.json').read_text())
OPS=json.loads(archived('WP23_R2_ARTIFACTS/WP23_R2_OPERATION_PROVENANCE.json').read_text())
CANDIDATES=sorted((ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime').glob('*.cs'))
MIGRATED=[]
FAILED=[]

def find(qid,ref,fragment):
    old_path=ref['file']; old_line=ref['line'];base=ROOT/old_path
    if not base.is_file():return None
    text=base.read_text(encoding='utf-8-sig').splitlines()
    # Prefer the exact existing line, then the nearest same-file match.
    hits=[(base,i+1) for i,t in enumerate(text) if fragment in t]
    if not hits:
        for f in CANDIDATES:
            if f==base:continue
            for i,t in enumerate(f.read_text(encoding='utf-8-sig').splitlines()):
                if fragment in t:hits.append((f,i+1))
    if not hits:return None
    # The same helper method may be called by national reporting and by the
    # read-only physical projection. Preserve the ORIGINAL operation's semantic
    # owner; an arbitrary substring match is not sufficient evidence.
    preferred={
        'AHU_FAN_IDENTITY':'AcceptedPhysicalEnergyProjectionCoordinator.cs',
    }.get(qid)
    if preferred and any(f.name==preferred for f,_ in hits):
        hits=[(f,n) for f,n in hits if f.name==preferred]
    best=min(hits,key=lambda x:(x[0]!=base,abs(x[1]-old_line),str(x[0])))
    target,line=best
    return {'file':str(target.relative_to(ROOT)).replace('\\','/'),
            'line':line,'sha256':hashlib.sha256(target.read_bytes()).hexdigest(),
            'source_text':target.read_text(encoding='utf-8-sig').splitlines()[line-1],
            'previous_file':old_path,'previous_line':old_line,
            'classification':'RELOCATED' if str(target.relative_to(ROOT))!=old_path else
                'LINE_MOVED' if line!=old_line else 'UNCHANGED'}

for q in D['dictionary']:
    found=find(q['id'],q['source'],q['source'].get('excerpt') or q['source_member'])
    if found is None:
        found=find(q['id'],q['source'],q['source_member'])
    if found is None:FAILED.append(('quantity',q['id'],q['source']['file']));continue
    q['source'].update(file=found['file'],line=found['line'],excerpt=found['source_text'])
    q['source_sha256']=found['sha256'];MIGRATED.append(dict(id=q['id'],kind='quantity',**found))
for op in OPS:
    ref=op['source']; found=find(op['id'],ref,ref['excerpt'])
    if found is None:
        FAILED.append(('operation',op['id'],ref['file']));continue
    ref.update(file=found['file'],line=found['line'],excerpt=found['source_text'],sha256=found['sha256'])
    MIGRATED.append(dict(id=op['id'],kind='operation',**found))

with (OUT/'WP23_R3_PROVENANCE_MIGRATION.csv').open('w',newline='') as f:
    cols=['kind','id','previous_file','previous_line','file','line','classification','sha256','source_text']
    writer=csv.DictWriter(f,fieldnames=cols);writer.writeheader();writer.writerows({k:v for k,v in x.items() if k in cols} for x in MIGRATED)
(OUT/'WP23_R3_R1_DICTIONARY.json').write_text(json.dumps(D,indent=2,ensure_ascii=False)+'\n')
(OUT/'WP23_R3_R2_OPERATIONS.json').write_text(json.dumps(OPS,indent=2,ensure_ascii=False)+'\n')
(OUT/'WP23_R3_PROVENANCE_STATUS.json').write_text(json.dumps({'r1_quantities':len(D['dictionary']),
'r2_operations':len(OPS),'mapped':len(MIGRATED),'unmapped':FAILED,
'notice':'R1/R2 source snapshots are retained as historical inputs; no numerical physics recertification implied.'},indent=2,ensure_ascii=False)+'\n')
print('WP23 R3 provenance',len(MIGRATED),'mapped',len(FAILED),'unmapped')
for f in FAILED:print('UNMAPPED',f)
sys.exit(1 if FAILED else 0)
