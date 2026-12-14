#!/usr/bin/env python3
"""Independent thermal-state and service audit. Sensitivities are not normative admissions."""
import csv,json,math,sys,collections as C
from pathlib import Path
import numpy as np
out,parent=map(Path,sys.argv[1:]); checks=[]; monthly=[]; biv=[]
def write(name,rows):
 with (out/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def ck(m,k,x,y,tol=1e-8):
 e=abs(x-y);checks.append(dict(month=m,quantity=k,actual=x,expected=y,error=e));assert e<=tol,(m,k,x,y)
def at(x,i):return list(x.values())[i]
def eta(q,g,a):
 if q<=0:return 0 if g>0 else 1
 r=g/q
 return a/(a+1) if abs(r-1)<1e-12 else (1-r**a)/(1-r**(a+1))
def cop(s,t,f):return .36*(273.15+s)/(s-t)*f
p=json.loads((out/'cross-class/maximum-reference-trace.json').read_text())[0]['data']['b11D'];z=p['heating']['zones'][0];L=z['ledger'];d=z['heatingDistribution']['months'];b=z['finalBalance']['serviceBalanceMonths'];cells=z['referenceHeatPumpCrossClassCells'];assert not p['statutoryAdmission'] and not p['scenario']['isComplete'] and p['definition']['surfaceHeatingEnvelopeAssociations']==[]
ref=list(csv.DictReader((out/'cross-class/B11D_T46_REFERENCE_MONTHLY_12.csv').open()));base=parent/'cross-class/B11D_T46_REFERENCE_MONTHLY_12.csv';assert (out/'cross-class/B11D_T46_REFERENCE_MONTHLY_12.csv').read_bytes()==base.read_bytes()
BF=153.6;BGF=192;LT=p['allowableLt'];LV=p['referenceLv'];tau=5760/(LT+LV);a=1+tau/15;fk=1+15/33
for i,(v,s,r) in enumerate(zip(d,b,ref)):
 m=i+1;n=v['calendarDays'];hd=s['heatingDays'];f=s['heatingFraction'];t=v['monthlyOutdoorTemperatureCelsius'];g=s['baseGains'];w=s['finalDhwRecovery'];q=(LT+LV)*(20-t)*n*24/1000;ck(m,'signed heat transfer',s['signedHeatTransfer'],q);ck(m,'a',s['numericalParameter'],a)
 lim=20-(15+tau)*(g+w)/((30+tau)*(LT+LV)*.001*24*n);ck(m,'Eq6',v['heatingLimitTemperatureCelsius'],lim);load=max(0,(lim-t)/(lim+13));ck(m,'Eq5',v['heatingCircuitLoad'],load)
 sh=20+20*load**(1/1.1);ret=20+10*load**(1/1.1);ck(m,'Eq4',v['flowTemperatureCelsius'],sh);ck(m,'Eq3',v['returnTemperatureCelsius'],ret)
 emit=.88*BF*hd*24/1000;ck(m,'Eq64',at(L['heatingEmissionLosses'],i),emit)
 # Independently transcribed reference distribution conductances from Table26/27/28 lengths and OIB §8.1;
 # aggregated values are verified against the compiled receipt, not treated as an external oracle.
 pa=v['pipeAudit'];uc=.10*BF*.24*1.25+.35*BF*.45*1.04;uu=(7.5+.048*BF)*.24*1.50;ck(m,'conditioned UA',pa['conditionedConductanceWattsPerKelvin'],uc);ck(m,'unconditioned UA',pa['unconditionedConductanceWattsPerKelvin'],uu)
 mean=(sh+ret)/2;qc=uc*max(0,mean-20)*hd*24/1000;qu=uu*max(0,mean-(20+t)/2)*hd*24/1000;ck(m,'Eq67 conditioned',v['conditionedDistributionLossKilowattHours'],qc);ck(m,'Eq66 total',v['totalDistributionLossKilowattHours'],qc+qu)
 rec=emit+qc;ck(m,'Eq20',at(z['finalBalance']['recoverableHeatingLossesKilowattHours'],i),rec);loss=max(0,q*f);gain=g*f+rec+w;u=eta(loss,gain,a);ck(m,'Eq17/18',s['utilization'],u);req=max(0,loss+emit+qc+qu-u*gain);ck(m,'Eq127',s['requiredHeating'],req)
 rr=[c for c in cells if c['month']==m];h=sum(c['heat'] for c in rr);wh=sum(c['dhw'] for c in rr);ck(m,'cell heating heat',h,req);ck(m,'cell DHW heat',wh,s['requiredDhw']);baseh=basew=intervalh=linearh=smallw=0
 for c in rr:
  j,k=c['dailyClass'],c['hourlyClass'];pl=.974 if c['occupancy']<.5 else .974+.05*(c['occupancy']-.5);ck(m,'Table44 common cell factor',c['partLoad'],pl)
  if c['heat']:
   eh=c['heat']/cop(sh,j,pl);ck(m,'Eq128 H',c['heatingDrive'],eh);baseh+=eh
   # Fixed heat allocation: COP-only sensitivity, not an actual re-scheduled system.
   li=max(0,(lim-j)/(lim+13));intervalh+=c['heat']/cop(20+20*li**(1/1.1),j,pl);linearh+=c['heat']/cop(20+20*li,j,pl)
  if c['dhw']:
   ew=c['dhw']/cop(45,k,pl);ck(m,'Eq128 TW',c['dhwDrive'],ew);basew+=ew;smallw+=c['dhw']/cop(45,k,.588 if c['occupancy']<.5 else .588+.822*(c['occupancy']-.5))
 ck(m,'H ledger',at(L['generationFinalEnergyElectricityHeating'],i),baseh);ck(m,'TW ledger',at(L['generationFinalEnergyElectricityDhw'],i),basew)
 aux=at(L['auxiliaryEnergyHeating'],i)+at(L['auxiliaryEnergyDhw'],i);heb=baseh+basew+aux;ck(m,'HEB',float(r['actual_heb_kwh']),heb)
 # Per 1 W/K of explicitly heated external envelope, fixed allowable-LT and other inputs; do not promote.
 qextra=(fk-1)*(20-t)*n*24/1000;loss2=max(0,(q+qextra)*f);u2=eta(loss2,gain,a);req2=max(0,loss2+emit+qc+qu-u2*gain);extraDrive=(req2-req)*baseh/req if req else 0
 monthly.append(dict(month=m,heating_days=hd,heating_fraction=f,transfer=q,emission=emit,distribution=qc+qu,recoverable_heating=rec,recoverable_dhw=w,utilization=u,required_heat=req,monthly_sink=sh,heating_drive=baseh,dhw_drive=basew,aux=aux,heb=heb,published=float(r['expected_heb_kwh']),residual=heb-float(r['expected_heb_kwh']),interval_sink_drive_fixed_heat=intervalh,linear_interval_sink_drive_fixed_heat=linearh,small_area_dhw_drive_counterfactual=smallw,annex_a_extra_drive_per_WK_fixed_state=extraDrive))
# T48: calendar-only alternative shares; no assumption about actual operating days, storage or modulation.
N=[31,28,31,30,31,30,31,31,30,31,30,31];AD=[7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8];AM=[3.2,6.3,6.7,6.1,6.4,5.8,6.1,6,6.6,5.4,4.8,3.8]
for climate,T in [('RK',[.47,2.73,6.81,11.62,16.2,19.33,21.12,20.56,17.03,11.64,6.16,2.19]),('SK',[-3.5515,-1.175,3.0325,7.5625,11.947,15.496,17.2965,16.6285,13.5835,8.4025,2.225,-2.546])]:
 A=np.zeros((12,12));rhs=np.zeros(12)
 for i,n in enumerate(N):A[i,i]=n-15;A[i,(i+1)%12]=15;rhs[i]=T[(i+1)%12]-T[i]
 k=np.linalg.solve(A,rhs)
 for i,n in enumerate(N):
  vals=[T[i]+(j-15)*k[i]+(AM[i]-abs(14*k[i]))*math.sin(2*math.pi*j/n) for j in range(1,n+1)];bins=C.Counter(math.floor(x+.5) if x>=0 else math.ceil(x-.5) for x in vals);hg={j:max(0,20-j)*n for j,n in bins.items()};tot=sum(hg.values());eq=hg.get(-2,0);hp=sum(v for j,v in hg.items() if j>=-2);wood=sum(v for j,v in hg.items() if j<=-2);ck(i+1,climate+' overlap',hp+wood,tot+eq);biv.append(dict(climate=climate,month=i+1,calendar_days=n,degree_days=tot,exact_bivalence_days=bins.get(-2,0),overlap_degree_days=eq,hp_inclusive_fraction=hp/tot if tot else 0,wood_inclusive_hp_fraction=(hp-eq)/tot if tot else 0,printed_sum=(hp+wood)/tot if tot else 0))
for mode in ('default','selected'):
 assert (out/mode/'H5056_2_MONTHLY_1356.csv').read_bytes()==(parent/mode/'H5056_2_MONTHLY_1356.csv').read_bytes()
 rows=list(csv.DictReader((out/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv').open()));assert sum(r['monthly_pass']=='True' for r in rows)==(64 if mode=='selected' else 0);assert all(r['execution_state']=='NOT_EXECUTED' for r in rows if r['table']=='48')
write('B11F_MONTHLY.csv',monthly);write('B11F_T48_CALENDAR.csv',biv);write('B11F_CHECKS.csv',checks)
annual={k:sum(r[k] for r in monthly) for k in monthly[0] if k not in ('month','monthly_sink','heating_fraction','utilization')};summary=dict(checks=len(checks),max_error=max(r['error'] for r in checks),annual=annual,annex_a_factor=fk,cell_count=len(cells),bivalence_months=len(biv),unchanged_census_rows=2712,strict_admission='HOLD');(out/'B11F_SUMMARY.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
