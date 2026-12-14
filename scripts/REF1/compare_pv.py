"""Independent annual reporting comparisons from compiled REF1 PV receipts; no fitting."""
import csv,json,sys,collections,math
from pathlib import Path
root,out=map(Path,sys.argv[1:]); comp=out/'03_Comparison'; factors=out/'04_Conversion_Factors'
def read(p):return list(csv.DictReader(p.open()))
def write(p,rows):
 with p.open('w',newline='',encoding='utf-8') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
source=json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').read_text())['resultSets']; oracle={54+i:next(r for r in source if r['resultSet']==40+i) for i in range(4)}; vendor=read(comp/'oracle-comparison.csv'); vi={(r['oracle_case'],r['context'],r['quantity']):r['actual'] for r in vendor if r['standard'] in ['H5050 indicators','H5050 certificate']}
rows=read(factors/'compiled-pv-months.csv'); inp={(r['case_id'],r['month']):r for r in read(comp/'pv-conditional-inputs.csv')}; mf={int(r['month']):r for r in read(factors/'APH_AUT_EA_2025_STROM_mon.csv')}; af={'total':1.43,'nonrenewable':.43,'renewable':1.,'co2_g_per_kwh':74.}; group=collections.defaultdict(list)
for r in rows:group[r['case_id'],r['policy']].append(r)
annual=[]; ind=[]; checks=0
for (id,policy),rs in group.items():
 assert len(rs)==12; t=int(rs[0]['table']); cl=rs[0]['climate']; s=oracle[t]; x=s['tables']['reference' if cl=='RK' else 'site']; area=float(inp[id,'1']['area']); sums={k:math.fsum(float(r[k]) for r in rs) for k in ('demand_before_pv','gross_pv','net_pv','export','eeb','peb','pebnren','pebren','co2_kg')}; annual.append(dict(case_id=id,table=t,climate=cl,policy=policy,**{k:v/area for k,v in sums.items()},official_eeb=next(a['value'] for a in s['tables']['certificate']['metrics'] if a['quantity']=='EEB'+cl),official_peb=x['rows']['PEB_total']['EEB'],official_pebnren=x['rows']['PEB_nonrenewable']['EEB'],official_pebren=x['rows']['PEB_renewable']['EEB'],official_co2=x['rows']['CO2eq']['EEB'],official_export_sk=next(a['value'] for a in s['tables']['certificate']['metrics'] if a['quantity']=='PVEExport,SK'),vendor_eeb=vi.get((str(s['resultSet']),'EEB','EEB'+cl),'')))
 for ik,fk,ck,ctx in [('PEB_total','total','peb','PEB'),('PEB_nonrenewable','nonrenewable','pebnren','PEB_n.ern.'),('PEB_renewable','renewable','pebren','PEB_ern.'),('CO2eq','co2_g_per_kwh','co2_kg','CO2')]:
  for q,target in x['rows'][ik].items():
   def term(r):
    p=inp[id,r['month']];v={k:float(p[k]) for k in ['heating','dhw','heating_aux','dhw_aux','household']}; e={'HEB_TW':v['dhw'],'HEB_TW_HE':v['dhw_aux'],'HEB_RH':v['heating'],'HEB_RH_HE':v['heating_aux'],'HEB':sum(v[k] for k in ['heating','dhw','heating_aux','dhw_aux']),'HHSB':v['household'],'BelEB':0,'KEB':0,'EEB':float(r['eeb'])}[q]; f=float(mf[int(r['month'])][fk]) if policy=='vendor_monthly' else af[fk]; return e*f/(1000 if ik=='CO2eq' else 1)
   val=math.fsum(term(r) for r in rs)/area
   if q=='EEB':assert abs(val-sums[ck]/area)<1e-8;checks+=1
   ind.append(dict(case_id=id,table=t,climate=cl,policy=policy,indicator=ik,quantity=q,calculated=val,official=target,aph=vi.get((str(s['resultSet']),ctx+'_'+cl,q),''),delta=val-target,within_display_rounding=abs(val-target)<=.0050001))
write(factors/'pv-annual-comparison.csv',annual);write(factors/'pv-service-indicators.csv',ind)
print('Independent annual conversion checks',checks,'indicator counts',collections.Counter((r['table'],r['policy'],r['within_display_rounding']) for r in ind));print('T57',*[r for r in annual if r['table']==57],sep='\n')
