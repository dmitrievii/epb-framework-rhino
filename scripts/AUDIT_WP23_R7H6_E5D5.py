#!/usr/bin/env python3
"""Cross-standard evidence audit. Never authorizes statutory publication on its own."""
import argparse,csv,json,math,hashlib,zipfile,collections,pathlib,sys
P=pathlib.Path

def audit(root,e,parent):
    issues=[]; checks=0; result={}
    def check(ok,msg):
        nonlocal checks
        checks+=1
        if not ok: issues.append(msg)
    def read(rel): return json.loads((e/rel).read_text())
    def status(rel): return int((e/rel).read_text().strip())
    def close(a,b,tol=1e-8): return math.isfinite(a) and math.isfinite(b) and abs(a-b)<=tol*max(1,abs(a),abs(b))
    def keyset(rows,fn,n,label):
        keys=[fn(x) for x in rows];check(len(keys)==n and len(set(keys))==n,label+' coverage/uniqueness');return set(keys)
    with zipfile.ZipFile(parent) as z:
        files=[n for n in z.namelist() if not n.endswith('/') and (n.startswith('src/') or n.startswith('validation/AT2025_IMMUTABLE_ORACLE/') or n.startswith('validation/H5050_2_2026/'))]
        for n in files: check((root/n).is_file() and (root/n).read_bytes()==z.read(n),'parent content '+n)
        result['parent_source_and_oracle_files_checked']=len(files)
        result['parent_production_cs']=sum(n.startswith('src/') and n.endswith('.cs') for n in files)
    oracle=root/'validation/AT2025_IMMUTABLE_ORACLE'
    result['historical_oracle_lock_present']=(oracle/'ORACLE_LOCK.sha256').is_file()
    result['historical_oracle_verification_exit']=status('oracle.exit')
    result['h5050']={}
    edition_data={}
    for edition in (2025,2026):
        d=read(f'census{edition}/h5050-phase3.33-execution-census.json');cases=d['cases'];branches=d['branches'];edition_data[edition]=d
        ids=keyset(cases,lambda x:x['id'],44,f'H5050 {edition} cases'); expected={(x['id'],cl) for x in cases if x['scenarioCount']>0 for cl in ('reference','site')}
        observed=keyset(branches,lambda x:(x['id'],x['climate']),len(expected),f'H5050 {edition} branches');check(observed==expected,f'H5050 {edition} branch coverage')
        by_id=collections.defaultdict(list)
        for b in branches:
            by_id[b['id']].append(b)
            for metric in ('eeb','peb','nonRen','ren','co2'):check(close(b['actual'][metric]-b['target'][metric],b['delta'][metric]),f'H5050 {edition} delta {b["id"]} {metric}')
            check(close(max(abs(x) for x in b['delta'].values()),b['maxDelta']),'H5050 branch max');check(close(b['actual']['peb'],b['actual']['nonRen']+b['actual']['ren']),'H5050 PEB split')
        for x in cases:
            eligible=x['executionStatus']=='EXECUTED_COMPLETE' and x['completeScenarioCount']==6 and not x['blockerOpen'] and len(by_id[x['id']])==2 and all(b['complete'] and b['maxDelta']<=.011 for b in by_id[x['id']])
            check(not x['strictPart2Accepted'] or eligible,'H5050 unsupported acceptance '+x['id'])
        counts=collections.Counter(x['executionStatus'] for x in cases);strict=sum(x['strictPart2Accepted'] for x in cases);s=d['summary'];check(strict==s['strictAccepted'],'H5050 accepted count');check(sum(x['scenarioCount'] for x in cases)==s['scenariosMaterialized'],'H5050 scenario count');check(sum(x['completeScenarioCount'] for x in cases)==s['completeScenarios'],'H5050 complete count');check(sum(x['blockerOpen'] for x in cases)==s['openBlockers'],'H5050 blockers');check((status(f'census{edition}.exit')==0)==d['passed'],'H5050 exit agreement')
        result['h5050'][str(edition)]={'registered':len(cases),'branches':len(branches),'accepted':strict,'execution':dict(counts),'blockers':dict(collections.Counter(x['blockerCategory'] for x in cases)),'scenarios':s['scenariosMaterialized'],'complete_states':s['completeScenarios']}
    b25={(b['id'],b['climate']):b for b in edition_data[2025]['branches']};b26={(b['id'],b['climate']):b for b in edition_data[2026]['branches']};check(b25.keys()==b26.keys(),'edition identity'); changes=[]
    for k,b in b25.items():
        for m in b['actual']:check(b['actual'][m]==b26[k]['actual'][m],'edition calculation difference '+str(k)+m)
        for m,v in b['target'].items():
            if v!=b26[k]['target'][m]:changes.append([*k,m,v,b26[k]['target'][m]])
    check(changes==[['35-with-storage-and-solar-mandate','reference','eeb',22.77,21.35]],'edition correction identity');result['edition_target_changes']=changes
    d=read('recert_default/H5056_2_FINAL_RECERTIFICATION_113.json');cases=d['cases'];ids=keyset(cases,lambda x:x['id'],113,'H5056 cases');rows=list(csv.DictReader((e/'recert_default/H5056_2_MONTHLY_1356.csv').open()));ks=keyset(rows,lambda x:(x['id'],int(x['month'])),1356,'H5056 months');check(ks=={(i,m) for i in ids for m in range(1,13)},'H5056 month coverage');group=collections.defaultdict(list)
    for r in rows:
        group[r['id']].append(r)
        if r['actual_heb_kwh']:
            a,t,delta=map(float,(r['actual_heb_kwh'],r['expected_heb_kwh'],r['delta_kwh']));check(close(a-t,delta),'H5056 delta '+r['id']);check((abs(a-t)<=.011)==(r['numeric_pass']=='True'),'H5056 display acceptance '+r['id'])
        else:check(not r['delta_kwh'] and not r['numeric_pass'],'H5056 missing value not zero')
    for c in cases:
        rr=group[c['id']];obs=[abs(float(r['delta_kwh'])) for r in rr if r['delta_kwh']];check(len(obs) in (0,12),'H5056 partial vector '+c['id']);
        if obs:check(close(max(obs),c['monthlyMaxDeltaKWh']),'H5056 max '+c['id']);check((max(obs)<=.011)==c['monthlyPass'],'H5056 vector monthly acceptance '+c['id'])
        if c['classification']=='SOURCE_EXACT_PASS':check(bool(obs) and c['monthlyPass'] and not c['sourceOpenFindings'] and not c['runtimeOpenFindings'] and abs(c['annualDeltaKWhM2a'])<=.00501,'H5056 unsupported pass')
    counts=collections.Counter(c['classification'] for c in cases);check(dict(counts)==d['classificationCounts'],'H5056 classifications');check(counts['SOURCE_EXACT_PASS']==d['sourceExactPassCount'],'H5056 acceptance count');result['h5056']={'registered':len(cases),'accepted':d['sourceExactPassCount'],'executed':sum(bool(r['actual_heb_kwh']) for r in rows)//12,'monthly_rows':len(rows),'evaluated_cells':sum(bool(r['actual_heb_kwh']) for r in rows),'passing_cells':sum(r['numeric_pass']=='True' for r in rows),'classifications':dict(counts)}
    for standard in ('h5057','h5058'):
        d=read(f'ventcool/{standard}-2-alpha32-production-results.json');v=d['results'];check({x['Variant'] for x in v}=={1,2,3,4} and len(v)==4,standard+' variants');res=[]
        for x in v:
            check({b['Climate'] for b in x['Climates']}=={'reference','site'} and len(x['Climates'])==2,standard+' climate coverage')
            for b in x['Climates']:
                maxd=b['MaxMonthlyAbsoluteDeltaKWh'];check(math.isfinite(maxd) and maxd>=0,standard+' finite residual');check(not b['Status']=='PASS' or maxd<=d['toleranceMonthlyAbsoluteKWh'],standard+' unsupported climate pass');res.append({'variant':x['Variant'],'climate':b['Climate'],'status':b['Status'],'max_abs_kwh':maxd})
        check(sum(x['Status']=='PASS' for x in v)==d['passedVariants'],standard+' count');result[standard]={'registered':4,'accepted':d['passedVariants'],'branches':res}
    lighting=(e/'IVANCALC.Eaw.H5059.Validation.Tests.log').read_text();result['h5059']={'registered':3,'accepted':sum(f'PASS H 5059-2 Variant {i}' in lighting for i in range(1,4)),'exit':status('IVANCALC.Eaw.H5059.Validation.Tests.exit')};check(result['h5059']['accepted']==3 and result['h5059']['exit']==0,'lighting qualification')
    result['h5050_accounting_exit']=status('IVANCALC.Eaw.H5050.Validation.Tests.exit');check(result['h5050_accounting_exit']==0,'H5050 accounting suite')
    result['physical_monolithic_stub_build_pass']='Build succeeded.' in (e/'physical/build.log').read_text();result['physical_authoring_108_pass']='108/108 PASS' in (e/'physical/authoring.log').read_text();result['physical_regression_completed']=(e/'physical-run.exit').is_file() and status('physical-run.exit')==0 and all((e/'physical'/n).is_file() for n in ('e5c4.log','e5c1.log','regression.log'))
    result['audit_checks']=checks;result['audit_errors']=issues;result['evidence_consistent']=not issues
    result['statutory_admission']='HOLD';result['publication_authorized']=False;result['claim_boundary']='Evidence consistency is not normative acceptance. No automatic release authorization; original oracle lock, full certificate cells, unresolved source interpretations, and separate production/native qualification remain required.'
    return result

def main():
    p=argparse.ArgumentParser();p.add_argument('root',type=P);p.add_argument('evidence',type=P);p.add_argument('parent',type=P);p.add_argument('--out',type=P,required=True);a=p.parse_args()
    try:r=audit(a.root,a.evidence,a.parent)
    except Exception as ex:r={'evidence_consistent':False,'statutory_admission':'HOLD','publication_authorized':False,'audit_errors':[type(ex).__name__+': '+str(ex)]}
    a.out.write_text(json.dumps(r,indent=2)+'\n');print(json.dumps(r,indent=2));return 2 if r['evidence_consistent'] else 1
if __name__=='__main__':sys.exit(main())
