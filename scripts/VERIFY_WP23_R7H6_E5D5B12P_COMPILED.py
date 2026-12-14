#!/usr/bin/env python3
"""Compare independently calculated PV results and fresh compiled ledgers; verify parent regression."""
import argparse,csv,hashlib,io,json,math,re,zipfile
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('parent_b12m_evidence',type=Path);a=p.parse_args();e=a.evidence;c=e/'compiled'
def out(name,rows):
    with (e/('B12P_'+name+'.csv')).open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def digest(x):return hashlib.sha256(x).hexdigest()
for mode,rc in [('pv',2),('default',2),('consolidated',2),('conventional',2),('h5050',1),('Phase54',0)]:
    assert int((c/(mode+'.exit')).read_text())==rc,(mode,rc)
for mode in ('Phase510.final','IVANCALC.Eaw.H5050.ExecutionCensusValidation','IVANCALC.Eaw.H5056.Phase54.Tests'):
    assert int((c/(mode+'.build.exit')).read_text())==0,mode
    assert '0 Warning(s)' in (c/(mode+'.build.log')).read_text() and '0 Error(s)' in (c/(mode+'.build.log')).read_text(),mode
m=list(csv.DictReader((e/'B12P_MONTHLY.csv').open())); traces=json.loads((c/'pv/b5-boundary-trace.json').read_text()); assert len(traces)==8
mapping={'gross':'gross','grossKomp':'gross_komp','grossSolG':'gross_solargebot','net':'net','netKomp':'komp_net','export':'legal_export','eeb':'net_demand','heb':'heb_kwh','hh':'hhsb_kwh'}
rows=[]
for t in traces:
    n=t['table'];cl='SK' if t['semanticCase']=='REAL_SITE' else 'RK';v=t['data']['b12P'];ref=[x for x in m if int(x['table'])==n and x['climate']==cl];assert len(ref)==12
    assert not v['statutoryAdmission'] and not v['sourceClosed'] and v['batteryDispatchSourceClosed']==(n==54)
    assert v['monthlyFactorsSourceClosed']==(n!=57) and v['maximumCoverageFraction']==float(ref[0]['cap']) and not v['diagnostics']
    assert all(f['carrier']=='Electricity' for f in v['flows'])
    for i,x in enumerate(ref):
        expected={k:float(x[j]) for k,j in mapping.items()};expected.update(grossOpt=0.,peb=1.43*float(x['net_demand']),peBnr=.43*float(x['net_demand']),peBr=float(x['net_demand']),cO2=.074*float(x['net_demand']))
        expected['ledger_before_pv']=float(x['demand_before_pv']);expected['ledger_generation']=float(x['gross'])
        actual={k:v[k][i] for k in expected if not k.startswith('ledger_')};actual['ledger_before_pv']=math.fsum(f['energy'][i] for f in v['flows'] if not f['isExport']);actual['ledger_generation']=math.fsum(f['energy'][i] for f in v['flows'] if f['isExport'])
        for k,r in expected.items():
            d=actual[k]-r;assert abs(d)<=1e-8,(n,cl,i,k,d)
            rows.append(dict(table=n,climate=cl,month=i+1,quantity=k,compiled=actual[k],independent=r,delta=d,match=True))
out('COMPILED_COMPARISON',rows)
# Normalize only absolute fixture source paths embedded in exception strings, never numerical values or states.
rx=re.compile(r"(?:[A-Za-z]:)?[^\s'\";]*[/\\]validation[/\\]")
def norm(x):return re.sub(r'(?<= in )[^\n]*?[/\\]src[/\\]', 'src/', rx.sub('validation/',x)).replace('\\','/')
reg=[]
with zipfile.ZipFile(a.parent_b12m_evidence) as z:
    files=[n for n in z.namelist() if n.endswith('.csv') and n.split('/')[0] in ('default','consolidated','conventional','h5050')];assert len(files)==9
    for n in sorted(files):
        old=z.read(n);new=(c/n).read_bytes();o=list(csv.DictReader(io.StringIO(old.decode('utf-8-sig'))));r=list(csv.DictReader(io.StringIO(new.decode('utf-8-sig'))));assert len(o)==len(r) and o[0].keys()==r[0].keys(),n
        changed=0
        for i,(l,k) in enumerate(zip(o,r)):
            if l!=k:
                for key in l:
                    assert l[key]==k[key] or norm(l[key])==norm(k[key]),(n,i,key,l[key],k[key])
                changed+=1
        reg.append(dict(file=n,records=len(o),byte_identical=old==new,path_only_changed=changed,numerical_or_classification_changes=0,parent_sha256=digest(old),fresh_sha256=digest(new)))
out('REGRESSION',reg)
s=dict(compiled_vectors=len(traces),compiled_monthly_states=len(m),independent_compiled_comparisons=len(rows),max_delta=max(abs(x['delta']) for x in rows),regression_records=sum(x['records'] for x in reg),regression_files=len(reg),byte_identical_files=sum(x['byte_identical'] for x in reg),path_only_records=sum(x['path_only_changed'] for x in reg),phase54='PASS',strict_admission=0)
(e/'B12P_COMPILED_SUMMARY.json').write_text(json.dumps(s,indent=2)+'\n');print(json.dumps(s,indent=2))
