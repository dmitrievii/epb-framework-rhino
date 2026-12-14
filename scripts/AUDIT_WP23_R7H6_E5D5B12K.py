#!/usr/bin/env python3
"""Independent ledger and relative-service audit. Reference values are comparison-only."""
import csv,json,hashlib,sys,math
from pathlib import Path
E,P=map(Path,sys.argv[1:3]); root=Path(__file__).resolve().parents[1]
A='H5056_2_FINAL_RECERTIFICATION_113.csv'; M='H5056_2_MONTHLY_1356.csv'
months='january february march april may june july august september october november december'.split()
checks=0; maxerr=0.
def require(ok,label):
 global checks
 checks+=1
 if not ok: raise AssertionError(label)
def close(a,b,label,tol=1e-7):
 global maxerr
 maxerr=max(maxerr,abs(a-b));require(math.isfinite(a) and math.isfinite(b) and abs(a-b)<=tol,(label,a,b))
def rows(p):
 with p.open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
def write(name,data):
 with (E/name).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
parent={r['id']:r for r in rows(P/'consolidated'/A)}
ora=rows(root/'validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle-cells.csv');om={(int(r['table']),int(r['month'])):float(r['value']) for r in ora if r['semanticCase']=='MAX_REFERENCE' and r['month'] and r['unit']=='kWh/M'}
cert=json.load(open(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'))['resultSets']; comb={8:4,23:11,24:12,43:30,44:31}
def eeb_target(table):return next(m['value'] for r in cert if int(r['combination'])==comb[table] for m in r['tables']['certificate']['metrics'] if m['quantity']=='EEBRK,zul')
def state(d,label):
 require(not d['statutoryAdmission'] and not d['scenario']['isComplete'],label)
 b=d['allowableBenchmark'];it=b['iteration'];area=b['bgf'];require(it['converged'],label);close(it['absoluteDemandResidual'],abs(it['achievedAnnualHeatingDemand']-b['targetHwb']),label);require(it['absoluteDemandResidual']<=.01,label)
 close(sum(b['monthlyUsefulHeating'])/area,it['achievedAnnualHeatingDemand'],label)
 close(d['heatingPowerKw']+d['dhwPowerKw'],d['combinedPowerKw'],label)
 z=d['heating']['zones'][0];l=z['ledger'];f=z['finalBalance'];flows=d['carrierLedger']['flows'];v=[]
 for m in months:
  h=f['heatingComponentKilowattHours'][m];w=f['dhwComponentKilowattHours'][m];ah=l['auxiliaryEnergyHeating'][m];aw=l['auxiliaryEnergyDhw'][m];heb=h+w+ah+aw
  close(sum(x['energyKilowattHours'][m] for x in flows if x['use']==0),h,label);close(sum(x['energyKilowattHours'][m] for x in flows if x['use']==1),w,label);close(sum(x['energyKilowattHours'][m] for x in flows if x['use']==2),ah+aw,label);close(d['scenario']['heatingEnergyDemand'][m],heb,label)
  v.append(dict(h=h,w=w,ah=ah,aw=aw,heb=heb))
 close(sum(sum(x['energyKilowattHours'].values()) for x in flows)/area,d['scenario']['finalEnergyKilowattHoursPerSquareMetreYear'],label)
 return v
annual=[];monthly=[];pair=[];nwg=[];bench=[];reg=[];neg=[]
for mode in ('mixed','nwg'):
 rr={r['id']:r for r in rows(E/mode/A)}; mm={(r['id'],int(r['month'])):r for r in rows(E/mode/M)}
 traces=json.load(open(E/mode/'maximum-reference-trace.json'));require(len(traces)==(3 if mode=='mixed' else 2),mode)
 for t in traces:
  id=t['id'];table=t['table'];d=t['data'];require(not d['statutoryAdmission'],id);r=rr[id];require(r['production_execution_allowed']=='false',id);ref=float(r['official_annual_specific']);close(ref,float(parent[id]['official_annual_specific']),id)
  if mode=='mixed':
   c,p=d['conventional'],d['heatPump'];cv,pv=state(c,id),state(p,id);area=p['allowableBenchmark']['bgf'];close(area,c['allowableBenchmark']['bgf'],id);x=p['definition']['dhwTopology']['lossInput'];o=p['definition']['overrides'];require(x['systemUnitCount']==1 and x['hasCirculation']==(table!=8) and x['singleFamilyHouse']==(table==8),id);close(o['dhwMeanTemperatureCelsius'],45 if table==8 else 60,id);close(o['heatPumpThermodynamicQualityFactor'],.36,id);close(o['heatingFlowTemperatureCelsius'],40,id);close(o['heatingReturnTemperatureCelsius'],30,id)
   selected=[]
   for i,(a,b) in enumerate(zip(cv,pv),1):
    exp=om[table,i];v=a['h']+a['ah']+b['w']+b['aw'];close(v,d['selectedHEB'][i-1],id);close(v,float(mm[id,i]['actual_heb_kwh']),id);close(exp,float(mm[id,i]['expected_heb_kwh']),id);selected.append(v)
    monthly.append(dict(id=id,month=i,heating=a['h'],auxH=a['ah'],dhw=b['w'],auxD=b['aw'],heb=v,official=exp,delta=v-exp,pass_month=abs(v-exp)<=.005))
   hh=sum(x['energyKilowattHours'][m] for x in c['carrierLedger']['flows'] if x['use']==7 for m in months)/area
   heb=sum(selected)/area;close(heb,float(r['actual_annual_specific']),id);annual.append(dict(id=id,prior=float(parent[id]['actual_annual_specific']),heb=heb,official=ref,max_month_delta=max(abs(selected[i-1]-om[table,i]) for i in range(1,13)),heating=sum(x['h'] for x in cv),auxH=sum(x['ah'] for x in cv),dhw=sum(x['w'] for x in pv),auxD=sum(x['aw'] for x in pv),rating=p['combinedPowerKw'],eeb=heb+hh,eeb_official=eeb_target(table),admitted=False))
  else:
   fixed=sum(sum(x['energyKilowattHours'].values()) for x in d['inherited']['carrierLedger']['flows'] if x['use'] in (5,8));area=d['inherited']['allowableBenchmark']['bgf'];
   for k in ('inherited','actualGainBenchmark','literalRealGamma'):
    q=d[k];v=state(q,id+k);b=q['allowableBenchmark'];close(b['bgf'],area,id);close(b['heightFactor'],b['grossVolume']/area/3,id);heb=sum(x['heb'] for x in v)/area;ee=heb+fixed/area
    if k=='actualGainBenchmark':close(heb,float(r['actual_annual_specific']),id)
    else:close(ee,q['scenario']['finalEnergyKilowattHoursPerSquareMetreYear'],id)
    bench.append(dict(id=id,policy=k,lt=b['iteration']['transmissionConductanceWattsPerKelvin'],lv=b['lv'],target=b['targetHwb'],achieved=b['iteration']['achievedAnnualHeatingDemand'],height_factor=b['heightFactor'],normalized_target=b['targetHwb']/b['heightFactor']))
    nwg.append(dict(id=id,policy=k,heb=heb,official=ref,max_month_delta=max(abs(a['heb']-om[table,i]) for i,a in enumerate(v,1)),fixed_lighting_and_bsb_specific=fixed/area,eeb_conditional=ee,eeb_official=eeb_target(table),complete_compiled_eeb=k!='actualGainBenchmark',admitted=False))
    for i,a in enumerate(v,1):
     close(om[table,i],float(mm[id,i]['expected_heb_kwh']),id)
     if k=='actualGainBenchmark':close(a['heb'],float(mm[id,i]['actual_heb_kwh']),id)
     neg.append(dict(id=id,policy=k,month=i,heb=a['heb'],official=om[table,i],delta=a['heb']-om[table,i]))
for i in range(1,13):
 a,b=[next(x for x in monthly if x['id'].startswith(f'T{t}-') and x['month']==i) for t in (23,24)];close(a['dhw'],b['dhw'],i);close(a['auxD'],b['auxD'],i);pred=b['heating']+b['auxH']-a['heating']-a['auxH'];pub=b['official']-a['official'];require(abs(pred-pub)<=.010001,i);pair.append(dict(month=i,computed_heating_difference=pred,published_total_difference=pub,difference_residual=pred-pub,t23_residual=a['delta'],t24_residual=b['delta']))
for mode in ('default','consolidated','conventional','h5050'):
 for name in ([A,M] if mode!='h5050' else ['h5050-phase3.33-case-census.csv','h5050-phase3.33-branch-comparison.csv','h5050-phase3.33-blocker-matrix.csv']):
  require((E/mode/name).is_file(),(mode,name,"missing regression"))
  x=(E/mode/name).read_bytes();y=(P/mode/name).read_bytes();require(x==y,(mode,name));reg.append(dict(mode=mode,file=name,records=len(rows(E/mode/name)),sha256=hashlib.sha256(x).hexdigest(),identical=True))
coverage=rows(P/'B12J_COVERAGE.csv');require(len(coverage)==113,'coverage');require(sum(x['union_match']=='True' for x in coverage)==82,'matches');require(sum(x['union_executable']=='True' for x in coverage)==109,'exec');require(not any(abs(x['heb']-x['official'])<=.005 and x['max_month_delta']<=.005 for x in annual+nwg),'new match')
for name,data in [('ANNUAL',annual),('MONTHLY',monthly),('MFH_PAIR',pair),('NWG',nwg),('NWG_MONTHLY',neg),('BENCHMARK',bench),('COVERAGE',coverage),('REGRESSION',reg)]:
 if data:write('B12K_'+name+'.csv',data)
summary=dict(checks=checks,max_arithmetic_delta=maxerr,mixed_vectors=3,nwg_vectors=2,nwg_policies=6,mixed_months=len(monthly),nwg_months=len(neg),max_mfh_pair_delta=max(abs(x['difference_residual']) for x in pair),new_matches=0,union_matches=82,union_executable=109,strict_admission=0,regression_files=len(reg),regression_records=sum(x['records'] for x in reg),status='HOLD')
(E/'B12K_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
