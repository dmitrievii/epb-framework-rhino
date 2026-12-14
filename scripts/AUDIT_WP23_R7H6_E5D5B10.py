#!/usr/bin/env python3
"""Post-execution audit. Published reference numbers and parent receipts are never passed to production operators."""
import csv, json, sys, collections, hashlib
from pathlib import Path
out,parent=map(Path,sys.argv[1:3]); name='H5056_2_FINAL_RECERTIFICATION_113.csv'; month='H5056_2_MONTHLY_1356.csv'
def rows(p,key):
    with p.open(newline='') as f: return {tuple(r[k] for k in key):r for r in csv.DictReader(f)}
a=rows(parent/name,['id']); b=rows(out/'final_selected'/name,['id']); d=rows(out/'final_default'/name,['id']); assert len(a)==len(b)==len(d)==113 and a.keys()==b.keys()==d.keys()
am=rows(parent/month,['id','month']); bm=rows(out/'final_selected'/month,['id','month']); dm=rows(out/'final_default'/month,['id','month']); assert len(am)==len(bm)==len(dm)==1356 and am.keys()==bm.keys()==dm.keys()
def match(r): return bool(r['monthly_max_delta_kwh']) and abs(float(r['annual_delta']))<=.005 and float(r['monthly_max_delta_kwh'])<=.005
assert all(am[k]['expected_heb_kwh']==bm[k]['expected_heb_kwh']==dm[k]['expected_heb_kwh'] for k in am)
assert {k for k in a if match(a[k])}=={k for k in b if match(b[k])}; matched={k[0] for k in b if match(b[k])}; assert len(matched)==64
assert all(am[k]['actual_heb_kwh']==bm[k]['actual_heb_kwh'] for k in am if k[0] in matched)
assert not any(match(r) for r in d.values()); assert all(r['classification']!='SOURCE_EXACT_PASS' for r in b.values())
changed=[k[0] for k in a if a[k]['actual_annual_specific']!=b[k]['actual_annual_specific']]; assert all('MAX_REFERENCE' in k for k in changed)
assert all(r['classification']==a[k]['classification'] for k,r in b.items())
district={7,11,22,28,34,40,43,44}; boilers={5,6,9,10,21,26,27,29,31,33,35,37,39,41}; instantaneous={6,10,29,35}; pellets={5,9,21,27,33,39}; fans={9,10,11,33,34,35,37,39,40,41}
ledger=[]
for k,r in b.items():
    t=int(r['table']); sem=r['semantic_case']; issues=[]
    if r['execution_state']=='EXECUTED_B9_MAXIMUM_REFERENCE_DIAGNOSTIC':
        issues=['B10-17','B10-18','B10-20','B10-21']; issues+=['B10-19','B10-13','B10-14'] if t in pellets else (['B10-09','B10-10'] if t in district else ['B10-12','B10-14']);
        if t in {43,44}: issues+=['B10-22','B10-23']
    elif sem!='MAX_REFERENCE' and t in district:
        issues=['B10-06','B10-08','B10-09','B10-10'];
        if t in fans: issues+=['B10-11']
        if sem=='REAL_SITE': issues+=['B10-07']
    elif sem!='MAX_REFERENCE' and t in boilers:
        issues=['B10-06','B10-12','B10-21'];
        if t in instantaneous: issues+=['B10-15','B10-16','B10-14']
        else: issues+=['B10-14']
        if t in pellets: issues+=['B10-13']
        if t in fans: issues+=['B10-11']
        if sem=='REAL_SITE': issues+=['B10-07']
    elif sem=='MAX_REFERENCE': issues=['B10-17']
    ledger.append(dict(id=r['id'],table=t,semantic_case=sem,family=r['family'],fixture=r['fixture'],reference_annual=r['official_annual_specific'],selected_annual=r['actual_annual_specific'],default_annual=d[k]['actual_annual_specific'],selected_monthly_max_abs_delta=r['monthly_max_delta_kwh'],default_monthly_max_abs_delta=d[k]['monthly_max_delta_kwh'],numeric_selected_strict=match(r),numeric_default_strict=match(d[k]),parent_selected_same_annual=a[k]['actual_annual_specific']==r['actual_annual_specific'],numerical_status='MATCH_DIAGNOSTIC' if match(r) else ('MISMATCH' if r['actual_annual_specific'] else 'NO_RESULT'),inherited_classification=r['classification'],source_open_findings=r['source_open_findings'],runtime_open_findings=r['runtime_open_findings'],b10_review_dependencies=';'.join(issues),strict_source_admission='HOLD',execution_state=r['execution_state']))
with (out/'B10_CASE_ADMISSION_113.csv').open('w',newline='') as f:
    w=csv.DictWriter(f,fieldnames=ledger[0].keys());w.writeheader();w.writerows(ledger)
# Integration gate assertions logged by compiled census, two allowable states per materialized run.
gates={}
for tag in ['final_selected','final_default']:
    lines=(out/(tag+'.log')).read_text().splitlines(); receipts=[l.split() for l in lines if l.startswith('B10_GATE_PASS ')]; assert len(receipts)==99 and len({l[1] for l in receipts})==99 and all(l[2]=='2' for l in receipts); gates[tag]=sum(int(l[2]) for l in receipts)
    assert (out/(tag+'.exit')).read_text().strip()=='2'
summary={'stage':'B10','statutory_admission':'HOLD','selected_strict_numeric':len(matched),'default_strict_numeric':sum(match(r) for r in d.values()),'strict_source_exact':0,'census_total':len(b),'selected_executed':sum(bool(r['actual_annual_specific']) for r in b.values()),'default_executed':sum(bool(r['actual_annual_specific']) for r in d.values()),'selected_status':dict(collections.Counter(r['numerical_status'] for r in ledger)),'classification':dict(collections.Counter(r['classification'] for r in b.values())),'matched_source_classification':dict(collections.Counter(r['classification'] for r in b.values() if match(r))),'selected_parent_matched_monthly_identical':len(matched)*12,'oracle_monthly_cells_checked_per_mode':1356,'changed_selected_annual_count':len(changed),'changed_selected_annual_ids':changed,'allowable_state_guard_receipts':gates,'admitted_operators':['B10-01 numerical policy','B10-02 Table35 cap','B10-03 Table19 cap'],'physical_hourly_changed':False,'limitations':'No full-vector source promotion, legacy HHSB fallback and inherited source gaps remain; native Rhino/report qualification not performed.'}
(out/'B10_VERIFICATION_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
