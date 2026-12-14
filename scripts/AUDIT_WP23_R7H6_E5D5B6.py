#!/usr/bin/env python3
"""Independent B6 audit. Validation targets are used for comparison only, never operator input."""
import csv,json,math,hashlib,pathlib,sys,collections,zipfile
root,ev,parent,a5,source_pdf,old_census,old_b8110=map(pathlib.Path,sys.argv[1:8])
checks=0
def check(v,msg):
 global checks
 checks+=1
 if not v: raise AssertionError(msg)
def near(a,b,msg):check(math.isfinite(a) and math.isfinite(b) and abs(a-b)<=1e-8*max(1,abs(b)),msg)
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def read(p):return json.loads(p.read_text())
def csvread(p):return list(csv.DictReader(p.open()))
def csvwrite(p,rows):
 with p.open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
receipt=read(ev/'b6-compiled-receipts.json')
rows=read(ev/'fresh-default/H5056_2_FINAL_RECERTIFICATION_113.json')['cases']
base=read(parent/'final-default/H5056_2_FINAL_RECERTIFICATION_113.json')['cases']
check(rows==base,'default case evidence identical')
for f in ['H5056_2_MONTHLY_1356.csv','H5056_2_FINAL_RECERTIFICATION_113.csv','b5-boundary-trace.json','gas-equation-trace.json','maximum-reference-trace.json','service-balance-trace.json']:
 check(sha(ev/'fresh-default'/f)==sha(parent/'final-default'/f),'default '+f)
check((ev/'default.exit').read_text().strip()=='2','expected strict HOLD exit')
check(len(rows)==113 and len(receipt['caseReceipts'])==113,'complete cases')
check(len({x['id'] for x in rows})==113,'unique cases')
caseout=[]
for a,b in zip(rows,receipt['caseReceipts']):
 check(a['id']==b['id'] and a['classification']==b['status'] and a['executionState']==b['execution'],'case identity')
 check(not b['gate']['EligibleForReview'] and not b['gate']['StatutoryPostingAuthorized'],'non-posting guard')
 check('ORACLE_INTEGRITY:Missing' in b['gate']['Blockers'],'integrity blocker')
 check(b['monthlyPass']==(a['monthlyPass'] is True),'monthly status')
 check(b['sourceOpenFindings']==a['sourceOpenFindings'],'source gap identity')
 caseout.append(dict(id=a['id'],table=a['table'],semantic_case=a['semanticCase'],classification=a['classification'],execution=a['executionState'],monthly_pass=a['monthlyPass'],annual_delta=a['annualDeltaKWhM2a'],monthly_max_delta=a['monthlyMaxDeltaKWh'],source_findings=';'.join(a['sourceOpenFindings']),runtime_findings=';'.join(a['runtimeOpenFindings']),blockers=';'.join(b['gate']['Blockers']),statutory_posting=False))
counts=collections.Counter(x['classification'] for x in rows);check(counts=={'SOURCE_GAP':74,'SOURCE_CONFLICT':9,'VALIDATION_CONFLICT':30},'classification counts')
exe=collections.Counter(x['executionState'] for x in rows);check(exe=={'EXECUTED_PRODUCTION':65,'EXECUTED_ALLOWABLE_REFERENCE_DIAGNOSTIC':33,'NOT_EXECUTED':11,'NO_H5056_ZONE':4},'execution counts')
check(sum(x['monthlyPass'] is True for x in rows)==0,'no monthly vector pass')
csvwrite(ev/'h5056_case_admission_matrix.csv',caseout)
# Independently recompute storage and compare source-defined negative controls at DHW-only months.
trace={(x['id'],m['balance']['month']):m for x in read(parent/'final-b4-hp-double-both/service-balance-trace.json') if x['table']==46 for m in x['data']['months']}
target={(x['id'],int(x['month'])):x for x in csvread(parent/'hp_seasonal_comparison.csv')}
hpout=[]
for x in receipt['hpReceipts']:
 k=x['id'],x['month'];m=trace[k];r=x['rec'];d=x['days'];ref=float(target[k]['reference_kwh']);v=max(150,1.5*153.6);sb=(.29+.019*v**.8)*d;bc=.48*45*24*d/1000;ec=.06*45*24*d/1000;storage=sb+bc+ec;req=m['balance']['usefulDhw']+m['dhwEmission']+m['dhwDistribution']+storage;el=1.005*req
 for name,val in [('VolumeL',v),('StandbyKWh',sb),('BaseConnectionKWh',bc),('CartridgeConnectionKWh',ec),('StorageKWh',storage),('RequiredDhwKWh',req),('ElectricInputKWh',el),('WithoutCartridgeKWh',1.005*(req-ec)),('WithoutConnectionsKWh',1.005*(req-ec-bc)),('WithoutEq54KWh',req)]:near(r[name],val,name)
 near(m['dhwStorage'],storage,'parent storage');near(m['dhwComponent'],el,'parent electric');near(m['heb'],x['heb'],'HEB receipt');check(x['active']==(m['balance']['heatingDays']>0),'active classification')
 # Negative controls freeze the rest of the monthly balance, so only show resulting HEB comparison for inactive heating months.
 hpout.append(dict(id=k[0],month=k[1],days=d,heating_active=x['active'],actual=x['heb'],reference=ref,residual=x['heb']-ref,storage_kwh=storage,standby_kwh=sb,base_connection_kwh=bc,cartridge_connection_kwh=ec,without_cartridge_residual=(x['heb']-el+r['WithoutCartridgeKWh']-ref) if not x['active'] else None,without_connections_residual=(x['heb']-el+r['WithoutConnectionsKWh']-ref) if not x['active'] else None,without_eq54_residual=(x['heb']-el+r['WithoutEq54KWh']-ref) if not x['active'] else None))
check(len(hpout)==24,'storage coverage');inactive=[x for x in hpout if not x['heating_active']];check(len(inactive)==8,'inactive count')
check(all(abs(x['without_connections_residual'])>.0050001 for x in inactive),'no omission closes inactive reference')
csvwrite(ev/'hp_storage_discriminator.csv',hpout)
# Exchanger arithmetic, check each input and source-boundary ownership; no inferred rating passed as an input.
fwtrace=[m for x in read(parent/'final-calendar-fw-both-pipes-full-fraction/b5-boundary-trace.json') if x['table'] in [43,44] for m in x['data']['months']]
check(len(fwtrace)==len(receipt['fw'])==48,'exchanger coverage')
for r,m in zip(receipt['fw'],fwtrace):
 x=m['input'];power=m['receipts']['Eq44_DHW']['exchangerPowerKW'];hours=2.5*x['usefulDhwKWh']/power;aux=.005*(44+.076*x['referenceAreaM2'])*hours
 for k,v in [('DhwPowerKW',power),('RuntimeHours',hours),('ElectricityKWh',aux),('RecoveryKWh',.5*aux),('SecondaryLossReductionKWh',.01*aux),('NetHebIncrementKWh',.49*aux)]:near(r[k],v,k)
# Frozen A5 and fresh B2 receipts. Recompute each comparison, not a count supplied by log.
expected={'e5d5a3.json':'8fb34007ef38f6ae9abaa65ee75edc4e308fa58fe3008b91367e0f265187ff75','e5d5a4.json':'e6c9f20a58acc2e7bc76f808083d8720167c8c307172874da6d4ecf3d806d3fc','e5d5a5.json':'c4ae9d15cf199e7728afd9dc372388f6e06e123a1ce00cee26c229fb68c7e5d5'}
for f,h in expected.items():check(sha(a5/f)==h,'A5 frozen '+f)
for f in ['e5d5b.json','e5d5b2.json','monthly_comparison.csv','all_hypotheses.csv']:
 check(sha(ev/'fresh-b2'/f)==sha(parent/'fresh-b2'/f),'B2 '+f)
for mode in ['default','mode1']:
 for f in ['h5057-2-alpha32-production-results.json','h5058-2-alpha32-production-results.json']:
  check(sha(ev/'fresh-b2'/mode/f)==sha(parent/'fresh-b2'/mode/f),'B2 default/candidate '+mode+f)
a5count=0
for x in read(a5/'e5d5a5.json'):
 for k,vs in x['selected'].items():
  for a,b in zip(vs,x['target'][k]):check(abs(a-b)<=.0050001,'A5 rounding');a5count+=1
check(a5count==672,'A5 count')
b2count=0
for x in csvread(ev/'fresh-b2/monthly_comparison.csv'):
 check(abs(float(x['actual'])-float(x['reference']))<=.0050001,'B2 rounding');b2count+=1
check(b2count==672,'B2 count')
# Recover historical limited-scope evidence, explicitly not new executions.
with zipfile.ZipFile(old_census) as z: prior=json.loads(z.read('consolidated.json'))
with zipfile.ZipFile(old_b8110) as z: b8110=json.loads(z.read('independent_audit.json'));b8110_exec=json.loads(z.read('b8110.json'))
check(b8110['monthlyReferencePassed']==456 and b8110['annualReferencePassed']==38 and b8110_exec['externalTransferMode']=='materialized-fixture-transfer','historic B8110 scope')
check(prior['h5059']['accepted']==3 and prior['h5059']['registered']==3,'historic H5059')
for ed in ['2025','2026']:check(prior['h5050'][ed]['registered']==44 and prior['h5050'][ed]['accepted']==0,'historic H5050 '+ed)
manifest=read(root/'validation/AT2025_IMMUTABLE_ORACLE/oracle-manifest.json');check(sha(source_pdf)==manifest['sourceStandards']['H5056_2_2025']['sha256'],'actual H5056-2 source PDF fingerprint')
check(not (root/'validation/AT2025_IMMUTABLE_ORACLE/ORACLE_LOCK.sha256').exists(),'original lock absent')
reg=read(root/'specification/WP23_R7H6_E5D5B6_OPERATOR_REGISTER.json');ops=reg['operators'];check(len({o['id'] for o in ops})==len(ops),'unique operator IDs');check(all(o['decision'] not in ['PASS_PRODUCTION','ADMITTED','STATUTORY_PASS'] for o in ops),'no authorization')
csvwrite(ev/'national_operator_admission_matrix.csv',ops)
summary=dict(checks=checks,compiled_assertions=receipt['checks'],h5056_classifications=dict(counts),h5056_execution=dict(exe),h5056_monthly_pass_vectors=0,h5056_strict_pass=0,h5057_frozen_cells=a5count,h5058_fresh_cells=b2count,h5050_historical={ed:prior['h5050'][ed] for ed in ['2025','2026']},h5059_historical=prior['h5059'],b8110_historical={'monthly_pass':456,'annual_pass':38,'transfer_mode':b8110_exec['externalTransferMode']},operator_rows=len(ops),hp_inactive_months=len(inactive),hp_inactive_max_residual=max(abs(x['residual']) for x in inactive),hp_inactive_max_no_connections_residual=max(abs(x['without_connections_residual']) for x in inactive),original_oracle_lock_present=False,h5056_source_pdf_sha256=sha(source_pdf),statutory_admission='HOLD',physical_solver_changed=False)
(ev/'independent_audit.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
