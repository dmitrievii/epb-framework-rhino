#!/usr/bin/env python3
"""Compare matched process evidence, exact uncompressed ZIP entry hashes and isolated matrix digests."""
import argparse, hashlib, json, pathlib, zipfile

def digest(z,n):
    h=hashlib.sha256()
    with z.open(n) as f:
        for b in iter(lambda:f.read(1024*1024),b''):h.update(b)
    return h.hexdigest()

def annual(a,b,case):
    x=json.loads((a/(case+'.json')).read_text());y=json.loads((b/(case+'.json')).read_text())
    for p,r in ((a,x),(b,y)):
        assert (p/(case+'.exit')).read_text().strip()=='0' and r['Status']=='PASS' and r['AcceptedHours']==9504
    with zipfile.ZipFile(a/(case+'.physical.zip')) as za,zipfile.ZipFile(b/(case+'.physical.zip')) as zb:
        assert set(za.namelist())==set(zb.namelist()) and len(za.namelist())==len(set(za.namelist()))==len(zb.namelist())
        hashes={n:digest(za,n) for n in sorted(za.namelist())}
        assert all(digest(zb,n)==v for n,v in hashes.items()),'Accepted export changed'
        fp=json.loads(zb.read('manifest.json'))['acceptedEvidenceFingerprint']
    profile=json.loads((b/(case+'.profile.json')).read_text()); names={p['Name']:p for p in profile}
    assert len(names)==len(profile) and all(p['ExclusiveSeconds']>=0 and p['InclusiveSeconds']>=p['ExclusiveSeconds'] and p['Calls']>0 and p['ExclusiveAllocatedBytes']>=0 for p in profile)
    total=sum(p['ExclusiveSeconds'] for p in profile)
    assert total<=y['Seconds']+.01 and names['export_operation']['Calls']==1 and names['export_reconcile']['Calls']==2 and names['accepted_fingerprint']['Calls']==3
    assert names['matrix_factorization']['Calls']<=names['matrix_rhs_solve']['Calls']
    return dict(case=case,status='PASS',accepted_evidence_fingerprint=fp,entries=len(hashes),entry_sha256=hashes,baseline_seconds=x['Seconds'],candidate_seconds=y['Seconds'],speedup=x['Seconds']/y['Seconds'],baseline_peak_bytes=x['PeakWorkingSetBytes'],candidate_peak_bytes=y['PeakWorkingSetBytes'],profiled_seconds=total,unprofiled_seconds=y['Seconds']-total,exclusive_phases=profile)

def matrix(a,b):
    def load(p):return {x['Zones']:x for x in map(json.loads,(p/'matrix_bench.jsonl').read_text().splitlines())}
    x,y=load(a),load(b);assert x.keys()==y.keys();out=[]
    for z in sorted(x):
        q,r=x[z],y[z];assert q['Status']==r['Status']
        if q['Status']=='HOLD':assert q['Reason']==r['Reason'];out.append(dict(zones=z,status='HOLD',reason=r['Reason']));continue
        assert q['ResultSha256']==r['ResultSha256'] and q['Hours']==r['Hours'] and q['Residual']==r['Residual']
        out.append(dict(zones=z,status='PASS',hours=q['Hours'],result_sha256=q['ResultSha256'],baseline_median_seconds=q['MedianSeconds'],candidate_median_seconds=r['MedianSeconds'],speedup=q['MedianSeconds']/r['MedianSeconds'],baseline_allocated_bytes=q['MedianAllocatedBytes'],candidate_allocated_bytes=r['MedianAllocatedBytes'],residual_joules=r['Residual']))
    return out

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--baseline',required=True,type=pathlib.Path);p.add_argument('--candidate',required=True,type=pathlib.Path);p.add_argument('--case',action='append',required=True);p.add_argument('--output',type=pathlib.Path,required=True);args=p.parse_args()
    result=dict(annual=[annual(args.baseline,args.candidate,c) for c in args.case],matrix=matrix(args.baseline,args.candidate));args.output.write_text(json.dumps(result,indent=2,allow_nan=False)+'\n');print('E4 exact archive, phase and matrix parity PASS')
