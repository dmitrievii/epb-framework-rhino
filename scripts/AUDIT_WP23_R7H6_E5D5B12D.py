#!/usr/bin/env python3
"""Independent frozen-input replay; compare reference values only after forward evaluation."""
import argparse,csv,json,math,collections
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('parent_evidence',type=Path);p.add_argument('--root',type=Path,default=Path(__file__).resolve().parents[1]);a=p.parse_args();E=a.evidence;P=a.parent_evidence;root=a.root
A='H5056_2_FINAL_RECERTIFICATION_113.csv';M='H5056_2_MONTHLY_1356.csv';T='service-balance-trace.json';checks=collections.Counter();maxerr=0.
def check(x,k):
 if not x:raise AssertionError(k)
 checks[k]+=1
def close(x,y,k):
 global maxerr
 check(math.isclose(x,y,rel_tol=1e-12,abs_tol=1e-8),(k,x,y) if not math.isclose(x,y,rel_tol=1e-12,abs_tol=1e-8) else k);maxerr=max(maxerr,abs(x-y))
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def rows(p):
 with p.open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
def write(name,r):
 with (E/('B12D_'+name+'.csv')).open('w',newline='',encoding='utf-8') as f:w=csv.DictWriter(f,fieldnames=list(r[0]));w.writeheader();w.writerows(r)
def qheat(loss,gain,a):
 if loss<=0:return 0.
 g=gain/loss
 if g>2:return 0.
 eta=a/(a+1) if g==1 else 1. if g<=0 else (1-g**a)/(1-g**(a+1))
 return max(0.,loss-eta*gain)
summary={};reg=[];monthly=[];annual=[];service=[];fans=[];fixtures=[];storage=[]
for mode,n,ex,pa in [('default',113,98,1),('period',58,58,4),('elementary',14,14,14),('consolidated',113,99,78)]:
 r=rows(E/mode/A);check(len(r)==n,'annual_count');check(sum(bool(x['actual_annual_specific']) for x in r)==ex,'executed');check(sum(x['monthly_pass']=='True' for x in r)==pa,'monthly_pass');check(not any(x['classification']=='SOURCE_EXACT_PASS' for x in r),'no_strict_admission');summary[mode]=dict(registered=n,executed=ex,numerical_matches=pa,strict=0)
 for x in r:
  if x['monthly_pass']=='True':check(abs(float(x['annual_delta']))<=.00501,'matched_annual')
for old,new in [('default','default'),('selected','consolidated')]:
 for file,key,actual in [(A,('id',),'actual_annual_specific'),(M,('id','month'),'actual_heb_kwh')]:
  b={tuple(x[k] for k in key):x for x in rows(P/old/file)};c={tuple(x[k] for k in key):x for x in rows(E/new/file)};check(b.keys()==c.keys(),'regression_keys');changed=[]
  for k,x in b.items():
   y=c[k];u=x[actual];v=y[actual];same=u==v or (u and v and math.isclose(float(u),float(v),abs_tol=1e-8,rel_tol=1e-12));
   if not same:changed.append(k[0]);check(int(x['table']) in ({23,24} if new=='default' else {8,23,24,54,55,56,57}),'changed_scope')
   if old=='selected' and file==A and x['monthly_pass']=='True':check(same and y['monthly_pass']=='True','preserve_historical_match')
  reg.append(dict(parent=old,new=new,file=file,records=len(b),numeric_unchanged=len(b)-len(changed),numeric_changed=len(changed),affected_ids=';'.join(sorted(set(changed)))))
refs={(r['id'],int(r['month'])):float(r['expected_heb_kwh']) for r in rows(E/'elementary'/M)}
for x in read(E/'elementary'/T):
 id=x['id'];t=x['table'];d=x['data'];area=d['area'];bf=.8*area;tot=0.;qannual=0.
 for i,m in enumerate(d['months'],1):
  b=m['balance'];days=m['period']['calendarDays'];h=24*days;recovery=b['preBalanceDhwRecovery'];q=qheat(b['signedHeatTransfer'],b['baseGains']+recovery,b['numericalParameter']);close(q,b['requiredHeating'],'full_month_qh');qannual+=q
  if t in (23,24) or t>=54:
   n=36 if t in (23,24) else 1;vol=max(150,1.5*bf/n);conn=1.34 if n==36 else .54;age=1.4 if n==36 else 1.;store=n*(age*(.29+.019*vol**.8)*days+conn*45*h/1000);em=.083*bf*h/1000;br=.2*bf*2.42*h/1000;use=area*(.028 if n==36 else .021)*days
   for k,v in [('dhwStorage',store),('dhwEmission',em),('dhwBranch',br),('dhwDistribution',br)]:close(m[k],v,k)
   close(b['usefulDhw'],use,'useful_dhw');close(recovery,store+em+br,'dhw_recovery');tw=use+store+em+br
  else:tw=b['usefulDhw']+m['dhwEmission']+m['dhwDistribution']+m['dhwStorage']
  dhw=1.005*tw;heat=q*(.935 if t>=54 else 1+1.25*{8:.65,23:.42,24:.60}[t]);fan=0.
  if t>=54:
   q0=qheat(b['signedHeatTransfer'],b['baseGains'],b['numericalParameter']);fan=bf*2.6*.28*1500/3600000*24*(days if q0>1e-12 else 0)
  for k,v in [('heatingComponent',heat),('dhwComponent',dhw),('auxHeating',fan),('auxDhw',0)]:close(m[k],v,k)
  heb=heat+dhw+fan;close(heb,m['heb'],'elementary_heb');ref=refs[id,i];check(abs(heb-ref)<=.00501,'elementary_monthly_reference');tot+=heb;monthly.append(dict(id=id,month=i,heat=heat,dhw=dhw,fan=fan,independent_heb=heb,compiled_heb=m['heb'],reference=ref,delta=heb-ref))
 r=next(r for r in rows(E/'elementary'/A) if r['id']==id);close(tot/area,float(r['actual_annual_specific']),'elementary_annual');annual.append(dict(id=id,annual_heb=tot/area,reference=r['official_annual_specific'],max_month_error=max(abs(z['delta']) for z in monthly if z['id']==id),source_admission=False))
 if t>=54:check(qannual/area<=32.5,'conditional_table38_first_band')
 if t in (23,24):check(d['annexD']['unitCount']==36 and d['annexD']['equipmentMultiplicity']==36,'annexD_context');close(d['annexD']['meanUnitGrossFloorAreaSquareMetres'],area/36,'mean_area')
for n in [10,36]:
 area=2944.5858;v=max(150,1.5*.8*area/n);s=n*(1.4*(.29+.019*v**.8)*365+1.34*45*8760/1000);storage.append(dict(units=n,mean_gross_area=area/n,storage_volume_per_unit=v,total_volume=n*v,annual_storage_loss=s))
# Service-level check uses frozen compiled energy receipts, not an independent full-system reconstruction.
o={x['combination']:x['tables'] for x in read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json')['resultSets']};mapping={5:'1',6:'2',7:'3',8:'4',9:'5',10:'6',11:'7',21:'9',22:'10',23:'11',24:'12',26:'14',27:'15',28:'16',29:'17',31:'19',33:'21',34:'22',35:'23',37:'25',39:'27',40:'28',41:'29',43:'30',44:'31',54:'35-without-storage',55:'35-with-storage',56:'35-with-storage-and-solar-mandate'}
f={'el':(1.43,.43,1,.074),'wood':(1.13,.10,1.03,.009),'gas':(1.10,1.10,0,.201),'dh':(1.19,.80,.39,.118),'chp':(.71,.05,.66,.022)}
traces={x['id']:x for x in read(E/'consolidated'/T)}
for x in traces.values():
 t=x['table'];d=x['data'];id=x['id']
 if t not in mapping:continue
 preset=d['preset'].lower();h='el' if t>=54 else 'wood' if 'pellet' in preset or t in (8,24) else 'dh' if 'district' in preset and t<43 else 'chp' if t in (43,44) else 'gas';tw='el' if t in (8,23,24) or t>=54 else h
 ref=o[mapping[t]]['site' if x['semanticCase']=='REAL_SITE' else 'reference']['rows']
 for k,c,ca in [('heatingComponent','HEB_RH',h),('dhwComponent','HEB_TW',tw),('auxHeating','HEB_RH_HE','el'),('auxDhw','HEB_TW_HE','el')]:
  en=sum(m[k] for m in d['months'])
  for n,v in zip(['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'],f[ca]):
   val=en*v/d['area'];r=ref[n][c];check(abs(val-r)<=.005000001,'h5050_service_indicator');service.append(dict(id=id,combination=mapping[t],service=c,carrier=ca,annual_kwh=en,indicator=n,actual=val,reference=r,delta=val-r))
 for m in d['months']:close(m['heb'],sum(m[k] for k in ('heatingComponent','dhwComponent','auxHeating','auxDhw')),'service_sum')
def walk(o):
 if isinstance(o,dict):
  if all(k in o for k in ('flow','dailyHours','heatingDays','fan')):yield o
  else:
   for v in o.values():yield from walk(v)
 elif isinstance(o,list):
  for v in o:yield from walk(v)
for x in read(E/'consolidated/b5-boundary-trace.json'):
 for f in walk(x['data']):
  pwr=f['flow']*(f['supplySFP']+f['extractSFP'])/3600000;close(pwr,f['powerSupply']+f['powerExtract'],'fan_power');close(f['volume']*f['ach'],f['flow'],'fan_flow');check(f['dailyHours']==24,'fan_24h');
  for i,(day,hd,raw,ud,actual) in enumerate(zip(f['days'],f['heatingDays'],f['rawDemand'],f['usageDays'],f['fan']),1):
   independent_days=day if raw>1e-12 else 0;check(hd==independent_days,'fan_hwb_days');val=pwr*f['dailyHours']*ud*hd/day;close(val,actual,'fan_energy');b=traces[x['id']]['data']['months'][i-1]['balance'];q=qheat(b['signedHeatTransfer'],b['baseGains'],b['numericalParameter']);fans.append(dict(id=x['id'],month=i,calendar_days=day,hwb_days=hd,base_gain_days=day if q>1e-12 else 0,fan_kwh=val,compiled_kwh=actual))
for x in read(E/'h5050/B12B_FIXTURE_RECEIPTS.json'):
 if x['Id'] not in ('11','12','17','23'):continue
 an=x['AnnexD'];check(x['BuildingDwellingCount']==10 and an['UnitCount']==36 and an['EquipmentMultiplicity']==36,'cross_standard_equipment');close(an['MeanUnitGrossFloorAreaSquareMetres'],an['WholeBuildingGrossFloorAreaSquareMetres']/36,'h5050_mean_area');
 for use,arr in [('SpaceHeating','Heating'),('DomesticHotWater','Dhw')]:
  flows=[f for f in x['ActualH5050Flows'] if f['Use']==use];check(bool(flows),'h5050_native_flow');
  for i,v in enumerate(x[arr]):close(v,sum(f['Energy'][i] for f in flows),'h5050_native_flow_balance')
 fixtures.append(dict(combination=x['Id'],climate=x['Climate'],dwelling_count=x['BuildingDwellingCount'],equipment_count=an['EquipmentMultiplicity'],annexD_units=an['UnitCount'],mean_area=an['MeanUnitGrossFloorAreaSquareMetres'],heating_kwh=sum(x['Heating']),dhw_kwh=sum(x['Dhw'])))
for n,r in [('REGRESSION',reg),('MONTHLY',monthly),('ANNUAL',annual),('SERVICES',service),('FAN',fans),('FIXTURES',fixtures),('STORAGE',storage)]:write(n,r)
check((E/'Phase54.exit').read_text().strip()=='0','phase54');check((E/'h5050.exit').read_text().strip()=='1','h5050_hold');h=rows(E/'h5050/h5050-phase3.33-case-census.csv');check(len(h)==44 and sum(x['ExecutionStatus']=='EXECUTED_PARTIAL' for x in h)==36 and not any(x['StrictPart2Accepted'].lower()=='true' for x in h),'h5050_census')
result=dict(modes=summary,checks=dict(checks),total_checks=sum(checks.values()),max_arithmetic_deviation=maxerr,elementary_months=len(monthly),service_vectors=len(set(x['id'] for x in service)),service_indicators=len(service),fan_receipts=len(fans),fan_base_gain_day_disagreements=sum(x['hwb_days']!=x['base_gain_days'] for x in fans),fixture_receipts=len(fixtures),regression=reg,strict_admission=False);(E/'B12D_SUMMARY.json').write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2))
