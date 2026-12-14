"""Compare matched 113-vector recertification campaigns, ignoring only build-root paths in stack traces."""
import json, sys
from pathlib import Path
parent,candidate=map(Path,sys.argv[1:3]); parent_root,candidate_root=sys.argv[3:5]
name='H5056_2_FINAL_RECERTIFICATION_113.json'; a=json.loads((parent/name).read_text()); b=json.loads((candidate/name).read_text())
aa={x['id']:x for x in a['cases']}; bb={x['id']:x for x in b['cases']}
assert len(aa)==len(bb)==113 and aa.keys()==bb.keys()
fields=['actualAnnualSpecificKWhM2a','actualAnnualSpecificHtebKWhM2a','monthlyMaxDeltaKWh','classification','executionState','monthlyPass','diagnosticCodes','runtimeOpenFindings']
diffs=[]; paths_only=[]
for k,x in aa.items():
    y=bb[k]
    for f in fields:
        if x[f]==y[f]:continue
        if f=='runtimeOpenFindings' and [s.replace(parent_root,'<ROOT>') for s in x[f]]==[s.replace(candidate_root,'<ROOT>') for s in y[f]]:
            paths_only.append(k);continue
        diffs.append({'id':k,'field':f,'parent':x[f],'candidate':y[f]})
pa=parent/'H5056_2_MONTHLY_1356.csv';pb=candidate/pa.name
same=pa.read_bytes()==pb.read_bytes()
r={'vectors':len(aa),'executed_parent':a['executedProductionVectors'],'executed_candidate':b['executedProductionVectors'],'annual_source_exact_pass_parent':a['sourceExactPassCount'],'annual_source_exact_pass_candidate':b['sourceExactPassCount'],'classification_parent':a['classificationCounts'],'classification_candidate':b['classificationCounts'],'compared_fields':fields,'differences':diffs,'stack_trace_path_only_cases':paths_only,'monthly_csv_identical':same,'monthly_rows':len(pa.read_text().splitlines())-1}
print(json.dumps(r,indent=2));sys.exit(bool(diffs) or not same)
