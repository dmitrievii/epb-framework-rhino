#!/usr/bin/env python3
"""Independent arithmetic replay; forward uses only frozen compiled thermal states and registered equations.
References are read only after forward quantities have been reconstructed. No production admission.
"""
import collections as C, csv, json, math, sys, hashlib
from pathlib import Path
import numpy as np
from scipy.optimize import linprog
root, prior, ev=map(Path,sys.argv[1:]);checks=C.Counter();maxerr=0
N=[31,28,31,30,31,30,31,31,30,31,30,31]; AD=[7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8]; AM=[3.2,6.3,6.7,6.1,6.4,5.8,6.1,6,6.6,5.4,4.8,3.8]
def ck(k,a,b,tol=1e-8):
 global maxerr
 e=abs(a-b);assert math.isfinite(e) and e<=tol,(k,a,b,e);checks[k]+=1;maxerr=max(maxerr,e)
def write(name,rows):
 assert rows,name
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def readlines(name):return [json.loads(l) for l in (ev/name).open()]
def rnd(x):return math.floor(x+.5) if x>=0 else math.ceil(x-.5)
keys=['mode','id','heatingBasis','dhwPolicy','owner','period'];bkeys=keys+['ready','connected'];key=lambda r,ks:tuple(r[x] for x in ks)
raw=readlines('B11I_DISPATCH.jsonl'); monthly=readlines('B11I_MONTHLY.jsonl'); rejected=readlines('B11I_REJECTED.jsonl'); forward={}; states={}; groups=C.defaultdict(list); calcache={}
for mode in ('hp-buffer','boiler-buffer'):
 traces=json.loads((prior/f'baseline-{mode}'/'service-balance-trace.json').read_text()); rated=json.loads((prior/f'{mode}-rated-dhw'/'service-balance-trace.json').read_text()); assert len(traces)==2
 for tr in traces:
  id=tr['id'];p=tr['data'];z=p['zone'];s=z['finalBalance']['serviceBalanceMonths'];d=z['heatingDistribution']['months'];a=z['auxiliaryEnergy']['months'];ra=next(x for x in rated if x['id']==id)['data']['zone']['auxiliaryEnergy']['months'];T=p['outdoor'];assert not p['statutoryAdmission'];states[mode,id]=(s,d,a,ra)
  A=np.zeros((12,12));rhs=np.zeros(12)
  for i,n in enumerate(N):A[i,i]=n-15;A[i,(i+1)%12]=15;rhs[i]=T[(i+1)%12]-T[i]
  slope=np.linalg.solve(A,rhs)
  for i,n in enumerate(N):
   days=[T[i]+(j-15)*slope[i]+(AM[i]-abs(14*slope[i]))*math.sin(2*math.pi*j/n) for j in range(1,n+1)];cal=C.Counter((rnd(t),rnd(t-AD[i]*math.cos(2*math.pi*k/24))) for t in days for k in range(1,25));registered={(x['dailyClass'],x['hourlyClass']):x['calendarHours'] for x in z['bivalentJointCells'] if x['month']==i+1};assert cal==registered;checks['calendar_cells']+=len(cal);calcache[mode,id,i+1]=cal
for r in raw:
 k=key(r,keys);mode,id,hb,wp,owner,period=k;i=r['month'];s,d,a,ra=states[mode,id];s=s[i-1];d=d[i-1];cal=calcache[mode,id,i];f0={'From2005To2016':.30,'From2017To2022':.36,'From2023To2024':.38,'From2025':.42}[period];ck('table41',r['f0'],f0);assert not r['sourceClosed'];h=s['requiredHeating'];w=s['requiredDhw'];hd=s['heatingDays'];sink=d['flowTemperatureCelsius'];sink=40 if sink is None else sink;mean=d['meanHeatingCircuitTemperatureCelsius'];total=sum(cal.values());hp=lambda t:t>-2 or t==-2 and owner=='HeatPump';ht=lambda j,k:j if hb=='Daily' else k;welig=lambda j,k:wp=='HeatPumpOnly' or hp(j if wp=='AlternativeDaily' else k);degree=sum(max(0,20-ht(j,k))*v for (j,k),v in cal.items());cap=lambda s,t:8*(1-.00318*(s-35)+.0233*(t-7));cells=[];free=C.Counter();wh=C.Counter()
 for (j,k0),v in cal.items():
  temp=ht(j,k0);qh=h*max(0,20-temp)*v/degree if degree else 0;qw=w*v/total;hh=qh if hp(temp) else 0;ww=qw if welig(j,k0) else 0;heq=hh/cap(sink,temp) if hh else 0;cells.append((j,k0,v,qh,qw,hh,ww,heq))
  if welig(j,k0):free[k0]+=v-heq;wh[k0]+=ww
 out=C.defaultdict(float);peakH=peakB=peakAll=0
 for j,k0,v,qh,qw,hh,ww,heq in cells:
  dhw=wh[k0]*(v-heq)/free[k0] if welig(j,k0) and ww else 0;weq=dhw/cap(45,k0) if dhw else 0;f=heq+weq;mg=max(.5,f/v) if f else 1;fm=1+.2*(1-mg);rh=heq/mg;rw=weq/mg;fc=(rh+rw)/v;pl=.838 if fc<.5 else .177+.02*25-.02*fc*(25-41.1);bh=qh-hh;bw=qw-ww;br=(bh+bw)/8;eh=hh/(f0*(273.15+sink)/(sink-ht(j,k0))*pl*fm) if hh else 0;ew=dhw/(f0*(273.15+45)/(45-k0)*pl*fm) if dhw else 0;assert fc<=1+1e-10 and br<=v+1e-10
  peakH=max(peakH,fc);peakB=max(peakB,br/v);peakAll=max(peakAll,fc+br/v);out['boilerHeatingHours']+=v if bh>0 else 0
  for n,x in dict(hpHeating=hh,hpDhw=dhw,boilerHeating=bh,boilerDhw=bw,electricityH=eh,electricityW=ew,hpHeatingRuntime=rh,hpDhwRuntime=rw,boilerRuntime=br,coldHours=v if (hd>0 and not hp(ht(j,k0))) or not welig(j,k0) else 0).items():out[n]+=x
  checks['calendar_resource_bounds']+=2
 out.update(requiredH=h,requiredW=w,heatingDays=hd,flow=sink,meanHeating=mean,calendarHours=total,peakHpDuty=peakH,peakBoilerDuty=peakB,peakCombinedDuty=peakAll)
 for n,x in out.items():
  if n!='boilerHeatingHours':ck('dispatch_'+n,r[n],x)
 ck('heat_conservation_H',out['hpHeating']+out['boilerHeating'],h);ck('heat_conservation_W',out['hpDhw']+out['boilerDhw'],w)
 forward[key(r,keys)+(i,)]=out
for r in monthly:groups[key(r,bkeys)].append(r)
rejectkeys={key(r,bkeys) for r in rejected};assert len(rejectkeys)==len(rejected) and not rejectkeys.intersection(groups)
# Reconstruct loss calculation independently, including annual generator-owned cycling weights.
for k,g in groups.items():
 assert len(g)==12 and sorted(x['month'] for x in g)==list(range(1,13));mode,id,hb,wp,owner,period,ready,connected=k;data=[forward[k[:6]+(i,)] for i in range(1,13)];annualh=sum(x['boilerHeating'] for x in data);cycle=lambda x:x['heatingDays'] if ready not in ('DeliveredActiveMonthServiceCycling','DeliveredColdClassesServiceCycling') else (x['heatingDays'] if x['boilerHeating']>0 else 0) if ready=='DeliveredActiveMonthServiceCycling' else x['boilerHeatingHours']/24;days=sum(cycle(x) for x in data);hbridge=(200 if connected else 0)*7*60/(8*860);rating=states[mode,id][2][0]['dhwChargingPowerKilowatts'];wbridge=(384 if connected and wp!='HeatPumpOnly' else 0)*7*60/(rating*860);hf=min(.5,150/(1.25*153.6)**.9*max(0,1 if hbridge<=5 else (15-hbridge)/10));wf=min(.8,5/(1.25*153.6)**.35*max(0,1 if wbridge<5 else (20-wbridge)/15));totalcyc=0
 for r in g:
  i=r['month'];x=data[i-1];h=x['boilerHeating'];w=x['boilerDhw'];rt=(h+w)/8;plant=ready.startswith('Plant');avail=x['calendarHours'] if ready=='PlantCalendar' else (x['calendarHours'] if h+w>0 else 0) if ready.startswith('DeliveredActiveMonth') else x['coldHours'] if plant or h+w>0 else 0;hbasis=x['requiredH'] if plant else h;wbasis=x['requiredW'] if plant else w;frac=wbasis/(hbasis+wbasis) if hbasis+wbasis else 0;temp=max(40,x['meanHeating']+(45-x['meanHeating'])*frac);standby=max(0,avail-rt);sl=8*.04*(temp-20)/50*standby;op=(1.08/.73-1)*(h+w);ch=.5*.7*hf*cycle(x)/days*annualh if days else 0;cw=.5*.7*wf*w;cc=.6*(ch+cw);loss=sl+op+cc;assert hbasis+wbasis>0 or loss<=1e-8;hl=loss*(1-frac) if hbasis+wbasis else 0;wl=loss*frac;totalcyc+=ch
  for n,v in dict(availableHours=avail,runtimeHours=rt,standbyHours=standby,meanTemperature=temp,standbyLoss=sl,operatingLoss=op,heatingCycling=ch,dhwCycling=cw,combinedCycling=cc,heatingCyclingDays=cycle(x),annualHeatingCyclingDays=days,heatingLoss=hl,dhwLoss=wl,woodHeating=h+hl,woodDhw=w+wl).items():ck('boiler_'+n,r['boiler'][n],v)
  a=states[mode,id][2][i-1];ra=states[mode,id][3][i-1];ah=a['heatingTotalAuxiliaryKilowattHours'];aw=ra['dhwTotalAuxiliaryKilowattHours'];ck('aux_h_frozen',r['heatingAux'],ah);ck('aux_w_frozen',r['dhwAux'],aw);ck('HEB',r['heb'],x['electricityH']+x['electricityW']+h+w+hl+wl+ah+aw);assert not r['sourceClosed']
 ck('annual_heating_cycling_conservation',totalcyc,.5*.7*hf*annualh if days else 0)
# Only now load the independent published H5050 service indicators and reference monthly HEB.
oracle=json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').read_text());rs=next(x for x in oracle['resultSets'] if x['tables']['reference']['tableNumber']==112);assert rs['combination']=='33' and rs['tables']['site']['tableNumber']==113
F=np.array([[1.43,1.13],[.43,.10],[1,1.03],[.074,.009]]); cols={'Heating':'HEB_RH','DHW':'HEB_TW','Heating_aux':'HEB_RH_HE','DHW_aux':'HEB_TW_HE'};indicator_keys=['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'];bounds={};refs={};boundsrows=[]
for cl in ('reference','site'):
 for service,col in cols.items():
  r=np.array([rs['tables'][cl]['rows'][k][col] for k in indicator_keys]);refs[cl,service]=r;A=np.vstack([F,-F]);b=np.r_[r+.005,-r+.005];bs=[(0,None),(0,0) if service.endswith('aux') else (0,None)];out=[]
  for c in ([1,0],[0,1],[1,1]):
   lo=linprog(c,A_ub=A,b_ub=b,bounds=bs,method='highs');hi=linprog(-np.array(c),A_ub=A,b_ub=b,bounds=bs,method='highs');assert lo.success and hi.success;out.extend([lo.fun*192,-hi.fun*192])
  bounds[cl,service]=out;boundsrows.append(dict(climate=cl,service=service,electricity_min=out[0],electricity_max=out[1],wood_min=out[2],wood_max=out[3],total_min=out[4],total_max=out[5]))
write('B11I_CARRIER_INTERVALS.csv',boundsrows)
annual=[];indicators=[];dr=[];dgroups=C.defaultdict(list)
for r in raw:dgroups[key(r,keys)].append(r)
for k,g in dgroups.items():
 mode,id,hb,wp,owner,period=k;cl='reference' if id.endswith('REAL_REFERENCE') else 'site';sums={n:sum(x[n] for x in g) for n in ('requiredH','requiredW','hpHeating','hpDhw','boilerHeating','boilerDhw','electricityH','electricityW','hpHeatingRuntime','hpDhwRuntime','boilerRuntime')};eh=sums['electricityH'];ew=sums['electricityW'];he=bounds[cl,'Heating'];we=bounds[cl,'DHW'];f=g[0]['f0'];dr.append(dict(zip(keys,k),climate=cl,f0=f,**sums,heating_electricity_pass=he[0]<=eh<=he[1],dhw_electricity_pass=we[0]<=ew<=we[1],required_f0_H_min=f*eh/he[1],required_f0_H_max=f*eh/he[0],required_f0_DHW_min=f*ew/we[1],required_f0_DHW_max=f*ew/we[0],source_closed=False))
write('B11I_DISPATCH_ANNUAL.csv',dr)
# Common f0 necessary condition over both climates and services; diagnostic inversion, never a forward input.
fb=[];fg=C.defaultdict(list)
for r in dr:
 if r['period']=='From2005To2016':fg[tuple(r[x] for x in ('mode','heatingBasis','dhwPolicy','owner'))].append(r)
for k,g in fg.items():
 assert len(g)==2;lo=max(max(x['required_f0_H_min'],x['required_f0_DHW_min']) for x in g);hi=min(min(x['required_f0_H_max'],x['required_f0_DHW_max']) for x in g);fb.append(dict(zip(('mode','heatingBasis','dhwPolicy','owner'),k),common_f0_min=lo,common_f0_max=hi,continuous_intersection=lo<=hi,registered_period_intersection=any(lo<=v<=hi for v in (.30,.36,.38,.42)),source_closed=False))
write('B11I_COMMON_F0_FEASIBILITY.csv',fb)
basecsv={mode:list(csv.DictReader((prior/f'baseline-{mode}'/'H5056_2_MONTHLY_1356.csv').open())) for mode in ('hp-buffer','boiler-buffer')}
for k,g in groups.items():
 mode,id,hb,wp,owner,period,ready,connected=k;cl='reference' if id.endswith('REAL_REFERENCE') else 'site';data=[forward[k[:6]+(i,)] for i in range(1,13)];eh=sum(x['electricityH'] for x in data);ew=sum(x['electricityW'] for x in data);wh=sum(x['boiler']['woodHeating'] for x in g);ww=sum(x['boiler']['woodDhw'] for x in g);ah=sum(x['heatingAux'] for x in g);aw=sum(x['dhwAux'] for x in g);matches=0;carrier=0;common=dict(zip(bkeys,k),climate=cl)
 for service,e,w in [('Heating',eh,wh),('DHW',ew,ww),('Heating_aux',ah,0),('DHW_aux',aw,0)]:
  elo,ehi,wlo,whi,*_=bounds[cl,service];ind=F@np.array([e,w])/192;delta=ind-refs[cl,service];match=bool(np.all(np.abs(delta)<=.005+1e-9));pair=elo<=e<=ehi and wlo<=w<=whi;matches+=match;carrier+=pair;indicators.append(dict(**common,service=service,electricity=e,wood=w,electricity_min=elo,electricity_max=ehi,wood_min=wlo,wood_max=whi,carrier_pair_pass=pair,all_four_indicator_pass=match,max_indicator_delta=float(max(abs(delta)))))
 target=19.39 if cl=='reference' else 30.51;base={int(x['month']):float(x['expected_heb_kwh']) for x in basecsv[mode] if x['id']==id};errors=[abs(x['heb']-base[x['month']]) for x in g];total=sum(x['heb'] for x in g);ck('annual_carrier_conservation',total,eh+ew+wh+ww+ah+aw)
 annual.append(dict(**common,f0=g[0]['f0'],electricity_H=eh,electricity_DHW=ew,wood_H=wh,wood_DHW=ww,aux_H=ah,aux_DHW=aw,HEB=total,HEB_specific=total/192,target_annual=target,annual_delta=total/192-target,monthly_matches=sum(e<=.011 for e in errors),max_monthly_abs_error=max(errors),carrier_pairs_pass=carrier,full_service_indicator_matches=matches,source_closed=False))
write('B11I_ANNUAL.csv',annual);write('B11I_SERVICE_INDICATORS.csv',indicators)
# Explicitly check all rejected cases actually have an orphan cycling month under their plant-days policy.
for r in rejected:
 k=key(r,bkeys);assert r['reason']=='B11I: no service owner for boiler loss' and k[-2] in ('DeliveredActiveMonth','DeliveredColdClasses');data=[forward[k[:6]+(i,)] for i in range(1,13)];assert sum(x['boilerHeating'] for x in data)>0 and any(x['heatingDays']>0 and x['boilerHeating']+x['boilerDhw']==0 for x in data);checks['orphan_rejection']+=1
summary=dict(dispatch_annual=len(dr),dispatch_monthly=len(raw),boiler_hypotheses=len(annual)+len(rejected),boiler_evaluated=len(annual),boiler_rejected=len(rejected),boiler_monthly=len(monthly),independent_checks=sum(checks.values()),max_error=maxerr,check_counts=dict(checks),peak_combined_duty=max(x['peakCombinedDuty'] for x in raw),heating_electricity_matches=sum(x['heating_electricity_pass'] for x in dr),dhw_electricity_matches=sum(x['dhw_electricity_pass'] for x in dr),both_electricity_matches=sum(x['heating_electricity_pass'] and x['dhw_electricity_pass'] for x in dr),common_f0_intersections=sum(x['continuous_intersection'] for x in fb),registered_common_f0_intersections=sum(x['registered_period_intersection'] for x in fb),common_f0_cases=len(fb),fully_matched_annual=sum(abs(x['annual_delta'])<=.005 for x in annual),fully_matched_monthly=sum(x['monthly_matches']==12 for x in annual),all_service_carrier_matches=sum(x['carrier_pairs_pass']==4 for x in annual),all_service_indicator_matches=sum(x['full_service_indicator_matches']==4 for x in annual),statutory_admission='HOLD');(ev/'B11I_SUMMARY.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
