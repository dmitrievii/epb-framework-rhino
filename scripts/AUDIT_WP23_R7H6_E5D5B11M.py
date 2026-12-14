#!/usr/bin/env python3
"""Independent Python replay of B11M's diagnostic C# operator. Frozen B11L loads;
no validation target is an input to dispatch, runtime or boiler losses. No admission.
"""
import collections as C,csv,json,math,sys,hashlib
from pathlib import Path
import numpy as np
from scipy.optimize import linprog
root,prior,ev=map(Path,sys.argv[1:]);checks=C.Counter();maxerr=0

def ck(k,a,b,tol=1e-8):
 global maxerr
 e=abs(a-b);assert math.isfinite(e) and e<=tol,(k,a,b,e);checks[k]+=1;maxerr=max(maxerr,e)
def write(name,rows):
 assert rows,name
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def lines(n):return [json.loads(l) for l in (ev/n).open()]
def rnd(x):return math.floor(x+.5) if x>=0 else math.ceil(x-.5)
keys=('climate','heatingClimate','dhwClimate','weight','owner','dhwPolicy')
def key(r):return tuple(r['key'][x] for x in keys)
def readtrace(f):return {('reference' if t['id'].endswith('REAL_REFERENCE') else 'site'):t['data'] for t in json.loads((prior/f'freq-{f}'/'service-balance-trace.json').read_text())}
parent=[readtrace(0),readtrace(1)];state={};climates={};oracles={}
for cl in ('reference','site'):
 z=parent[0][cl]['zone'];state[cl]=(z['finalBalance']['serviceBalanceMonths'],z['heatingDistribution']['months'],z['auxiliaryEnergy']['months'])
 for name,p in zip(('mixed','site'),parent):
  climates[cl,name]=p[cl]['b11lFrequency']['months'];assert p[cl]['statutoryAdmission'] is False
  assert p[cl]['zone']['finalBalance']['serviceBalanceMonths']==state[cl][0]
raw=lines('B11M_DISPATCH.jsonl');bs=lines('B11M_BOILER.jsonl');reject=lines('B11M_DISPATCH_REJECTED.jsonl');br=lines('B11M_REJECTED.jsonl');forward={};groups=C.defaultdict(list);monthly=[];intervalrows=[]
# Independent replay uses numpy-free indexed calendar aggregation and closed-form COP, capacity and factors.
for r in raw:
 k=key(r);cl,hc,wc,weight,owner,wp=k;i=r['month']-1;st,dist,aux=state[cl];s=st[i];d=dist[i];H=climates[cl,hc][i];W=climates[cl,wc][i];days=H['daily'];wd=W['daily'];wh=W['hourly'];N=len(wh);hd=s['heatingDays'];qh=s['requiredHeating'];qw=s['requiredDhw'];sink=d['flowTemperatureCelsius'];sink=40 if sink is None else sink;mean=d['meanHeatingCircuitTemperatureCelsius'];hp=lambda t:t>-2 or t==-2 and owner=='HeatPump';welig=lambda j,h:wp=='HeatPumpOnly' or hp(j if wp=='AlternativeDaily' else h);dc=list(map(rnd,days));rawh=sum(20-t for t in days) if hd else 0;roundh=sum(20-t for t in dc) if hd else 0;rawcold=sum(20-t for t,j in zip(days,dc) if not hp(j)) if hd else 0;roundcold=sum(20-t for t in dc if not hp(t)) if hd else 0;exact=22*dc.count(-2) if hd else 0;rawthreshold=sum(20-t for t in days if t<-2) if hd else 0;counts=C.Counter(dc);cum=sum(sum((20-j)*n for j,n in counts.items() if -2<=j<=u) for u in counts if u>=-2) if hd else 0
 ratio=lambda a:a/rawh if rawh else 0
 litcold=ratio(roundcold);lithp=ratio(roundh-roundcold);pre=qh*litcold;post=litcold*(qh-qh*lithp)
 a=dict(rawHgt=rawh,roundedHgt=roundh,rawColdHgt=rawcold,roundedColdHgt=roundcold,exactClassHgt=exact,literalBothInclusiveRatio=ratio(roundh+exact),literalExclusiveRatio=ratio(roundh),literalCumulativeHpRatio=ratio(cum),literalPreHpBoiler=pre,literalPostHpBoiler=post,literalPreHpCoverageResidual=qh-qh*lithp-pre,literalPostHpCoverageResidual=qh-qh*lithp-post,rawThresholdColdHgt=rawthreshold)
 for n,v in a.items():ck('weight_'+n,v,r['weights'][n])
 # independently aggregate hours by service temperature class and raw degree numerator
 cal=C.defaultdict(lambda:[0,0.])
 for j,t in enumerate(days):
  for h in range(24):
   x=cal[(dc[j],rnd(wd[j]),rnd(wh[24*j+h]))];x[0]+=1;x[1]+=20-t if hd else 0
 den=24*(rawh if weight=='RawDailyWithinClassNormalized' else roundh);cap=lambda s,t:8*(1-.00318*(s-35)+.0233*(t-7));cells=[];free=C.Counter();wwsum=C.Counter()
 for (j,w,h),(n,degree) in cal.items():
  Hq=qh*(degree if weight=='RawDailyWithinClassNormalized' else (20-j)*n)/den if den else 0;Wq=qw*n/N;hh=Hq if hp(j) else 0;ww=Wq if welig(w,h) else 0;assert not hh or sink>j;heq=hh/cap(sink,j) if hh else 0;cells.append((j,w,h,n,Hq,Wq,hh,ww,heq))
  if welig(w,h):free[h]+=n-heq;wwsum[h]+=ww
 out=C.defaultdict(float);peakH=peakB=peakAll=0;mods=[];margin=C.Counter();runtime_h=C.Counter();runtime_w=C.Counter()
 for j,w,h,n,Hq,Wq,hh,ww,heq in cells:
  Wdel=wwsum[h]*(n-heq)/free[h] if ww else 0;weq=Wdel/cap(45,h) if Wdel else 0;full=heq+weq;mg=max(.5,full/n) if full else 1;fm=1+.2*(1-mg);rh=heq/mg;rw=weq/mg;fc=(rh+rw)/n;pl=.838 if fc<.5 else .177+.02*25-.02*fc*(25-41.1);bh=Hq-hh;bw=Wq-ww;brt=(bh+bw)/8
  eh=hh*(sink-j)/(.30*(273.15+sink)*pl*fm) if hh else 0;ew=Wdel*(45-h)/(.30*(273.15+45)*pl*fm) if Wdel else 0
  assert fc<=1+1e-10 and brt<=n+1e-10 and full<=n+1e-10;checks['calendar_resource_bounds']+=3
  if hh+Wdel>0:mods.append(mg)
  runtime_h[j]+=rh;runtime_w[h]+=rw
  peakH=max(peakH,fc);peakB=max(peakB,brt/n);peakAll=max(peakAll,fc+brt/n);out['boilerHeatingHours']+=n if bh>0 else 0;margin[h]+=Wdel+bw
  for name,x in dict(hpHeating=hh,hpDhw=Wdel,boilerHeating=bh,boilerDhw=bw,electricityH=eh,electricityW=ew,hpHeatingRuntime=rh,hpDhwRuntime=rw,boilerRuntime=brt,coldHours=n if hd>0 and not hp(j) or not welig(w,h) else 0).items():out[name]+=x
 for h,n in C.Counter(map(rnd,wh)).items():ck('hourly_DHW_margin',margin[h],qw*n/N)
 out.update(requiredH=qh,requiredW=qw,heatingDays=hd,flow=sink,meanH=mean,calendarHours=N,peakHpDuty=peakH,peakBoilerDuty=peakB,peakPlantDuty=peakAll,minimumModulation=min(mods,default=1),maximumModulation=max(mods,default=1))
 for name,x in out.items():
  if name!='boilerHeatingHours':ck('dispatch_'+name,r[name],x)
 ck('heat_conservation_H',out['hpHeating']+out['boilerHeating'],qh);ck('heat_conservation_W',out['hpDhw']+out['boilerDhw'],qw)
 common=H['daily']==W['daily'] and H['hourly']==W['hourly'];assert r['commonCalendar']==common and r['pairedSyntheticCounterfactual']!=common and not r['sourceClosed']
 if common:
  # This is an interval-index receipt, not a normative recomputation of FC. The two margins
  # are distinct statistical denominators. Report undefined and overloaded candidates explicitly.
  daily_margin={j:24*n for j,n in C.Counter(dc).items()} if hd else {};hourly_margin=C.Counter(map(rnd,wh))
  for j in sorted(runtime_h.keys()|runtime_w.keys()):
   rh=runtime_h[j];rw=runtime_w[j];rt=rh+rw
   if rt<=0:continue
   dh=daily_margin.get(j,0);whours=hourly_margin.get(j,0);intervalrows.append(dict(**r['key'],month=i+1,source_class=j,heating_runtime=rh,dhw_runtime=rw,combined_runtime=rt,daily_heating_margin=dh,hourly_calendar_margin=whours,ratio_daily=rt/dh if dh else None,ratio_hourly=rt/whours if whours else None,scope='diagnostic index projection; not an FC adoption'))
 forward[k+(i+1,)]=dict(out,**a);groups[k].append(r);monthly.append(dict(**r['key'],month=i+1,commonCalendar=common,**{n:out[n] for n in ('requiredH','requiredW','hpHeating','hpDhw','boilerHeating','boilerDhw','electricityH','electricityW','peakHpDuty','maximumModulation')},**a))
# Check rejected cases independently: positive raw degree falls in rounded class >= sink, so no finite positive-lift COP.
for r in reject:
 k=key(r);cl,hc,wc,weight,owner,wp=k;assert weight=='RawDailyWithinClassNormalized';st,dist,_=state[cl];bad=[]
 for i,m in enumerate(climates[cl,hc]):
  sink=dist[i]['flowTemperatureCelsius'];sink=40 if sink is None else sink
  if st[i]['requiredHeating']>0:
   bad.extend((i+1,rnd(t),sink) for t in m['daily'] if t<20 and rnd(t)>=sink and (rnd(t)>-2 or rnd(t)==-2 and owner=='HeatPump'))
 assert bad and all(f'month {i}, class {j}, sink {s:g}' in r['reason'] for i,j,s in bad);assert k not in groups;checks['invalid_positive_lift_rejected']+=1
assert len(groups)+len(reject)==60 and all(len(g)==12 for g in groups.values())
# Independently reconstruct boiler readiness, operation, cycling and service ownership.
bgroups=C.defaultdict(list)
for r in bs:bgroups[key(r)+(r['policy'],)].append(r)
for k,g in bgroups.items():
 assert len(g)==12;cl=k[0];policy=k[-1];data=[forward[k[:-1]+(i,)] for i in range(1,13)];annualh=sum(x['boilerHeating'] for x in data);cycle=lambda x:x['heatingDays'] if policy=='PlantCalendar' else (x['heatingDays'] if x['boilerHeating']>0 else 0) if policy=='DeliveredActiveMonthServiceCycling' else x['boilerHeatingHours']/24;days=sum(cycle(x) for x in data);hf=min(.5,150/(1.25*153.6)**.9);wf=min(.8,5/(1.25*153.6)**.35);totalcyc=0
 assert all(r['commonCalendar'] for r in groups[k[:-1]])
 for r in g:
  i=r['month'];x=data[i-1];h=x['boilerHeating'];w=x['boilerDhw'];rt=(h+w)/8;plant=policy=='PlantCalendar';avail=x['calendarHours'] if plant else (x['calendarHours'] if h+w>0 else 0) if policy=='DeliveredActiveMonthServiceCycling' else (x['coldHours'] if h+w>0 else 0);hbasis=x['requiredH'] if plant else h;wbasis=x['requiredW'] if plant else w;frac=wbasis/(hbasis+wbasis) if hbasis+wbasis else 0;temp=max(40,x['meanH']+(45-x['meanH'])*frac);standby=max(0,avail-rt);sl=8*.04*(temp-20)/50*standby;op=(1.08/.73-1)*(h+w);ch=.5*.7*hf*cycle(x)/days*annualh if days else 0;cw=.5*.7*wf*w;cc=.6*(ch+cw);loss=sl+op+cc;assert hbasis+wbasis>0 or loss<=1e-8;hl=loss*(1-frac) if hbasis+wbasis else 0;wl=loss*frac;totalcyc+=ch
  for n,v in dict(availableHours=avail,runtimeHours=rt,standbyHours=standby,meanTemperature=temp,standbyLoss=sl,operatingLoss=op,heatingCycling=ch,dhwCycling=cw,combinedCycling=cc,heatingCyclingDays=cycle(x),annualHeatingCyclingDays=days,heatingLoss=hl,dhwLoss=wl,woodHeating=h+hl,woodDhw=w+wl).items():ck('boiler_'+n,r['boiler'][n],v)
  aux=state[cl][2][i-1];ck('frozen_aux_H',r['heatingAuxFrozen'],aux['heatingTotalAuxiliaryKilowattHours']);ck('frozen_aux_W',r['dhwAuxFrozen'],aux['dhwTotalAuxiliaryKilowattHours']);ck('HEB',r['heb'],x['electricityH']+x['electricityW']+h+w+hl+wl+r['heatingAuxFrozen']+r['dhwAuxFrozen']);assert not r['sourceClosed']
 ck('annual_cycle_energy',totalcyc,.5*.7*hf*annualh if days else 0)
assert not br and len(bgroups)==90
# Read immutable source oracle only after forward replay. Joint four-indicator feasibility.
oracle=json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').read_text());rs=next(x for x in oracle['resultSets'] if x['tables']['reference']['tableNumber']==112);assert rs['combination']=='33';F=np.array([[1.43,1.13],[.43,.10],[1,1.03],[.074,.009]]);cols={'Heating':'HEB_RH','DHW':'HEB_TW','Heating_aux':'HEB_RH_HE','DHW_aux':'HEB_TW_HE'};indicator_keys=['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'];bounds={};refs={};boundsrows=[]
for cl in ('reference','site'):
 for service,col in cols.items():
  r=np.array([rs['tables'][cl]['rows'][k][col] for k in indicator_keys]);refs[cl,service]=r;A=np.vstack([F,-F]);b=np.r_[r+.005,-r+.005];bs0=[(0,None),(0,0) if service.endswith('aux') else (0,None)];out=[]
  for c in ([1,0],[0,1]):
   lo=linprog(c,A_ub=A,b_ub=b,bounds=bs0,method='highs');hi=linprog(-np.array(c),A_ub=A,b_ub=b,bounds=bs0,method='highs');assert lo.success and hi.success;out.extend([lo.fun*192,-hi.fun*192])
  bounds[cl,service]=out;boundsrows.append(dict(climate=cl,service=service,electricity_min=out[0],electricity_max=out[1],wood_min=out[2],wood_max=out[3]))
# Joint reference closure: all six annual carrier quantities must meet all four
# service-specific rounded indicator constraints AND the H5056 monthly-sum / annual HEB intervals.
joint=[]
for cl in ('reference','site'):
 A=[];b=[]
 for service,idx in [('Heating',(0,1)),('DHW',(2,3)),('Heating_aux',(4,)),('DHW_aux',(5,))]:
  for n,row in enumerate(F):
   v=np.zeros(6);v[list(idx)]=row[:len(idx)]/192;r=refs[cl,service][n];A.extend([v,-v]);b.extend([r+.005,-r+.005])
 # monthly values from directly source-checked B11L; annual display precision independent
 printed=[float(r['printed_HEB']) for r in csv.DictReader((prior/'B11L_T48_MONTHLY.csv').open()) if r['frequency_policy']=='mixed' and r['climate']==cl];assert len(printed)==12
 heb=19.39 if cl=='reference' else 30.51;mn=max(sum(printed)-.005*12,(heb-.005)*192);mx=min(sum(printed)+.005*12,(heb+.005)*192);assert mn<=mx
 A.extend([np.ones(6),-np.ones(6)]);b.extend([mx,-mn]);A=np.array(A);b=np.array(b)
 result=linprog(np.zeros(6),A_ub=A,b_ub=b,bounds=[(0,None)]*6,method='highs');assert result.success,(cl,result.message);checks['joint_reference_feasible']+=1
 for n,name in enumerate(('heating_electricity','heating_wood','dhw_electricity','dhw_wood','heating_aux','dhw_aux','total_HEB')):
  c=np.ones(6) if n==6 else np.eye(6)[n];lo=linprog(c,A_ub=A,b_ub=b,bounds=[(0,None)]*6,method='highs');hi=linprog(-c,A_ub=A,b_ub=b,bounds=[(0,None)]*6,method='highs');assert lo.success and hi.success;joint.append(dict(climate=cl,quantity=name,minimum=lo.fun,maximum=-hi.fun,monthly_printed_sum=sum(printed),annual_HEB_interval_min=mn,annual_HEB_interval_max=mx));checks['joint_projection']+=2
write('B11M_JOINT_REFERENCE_CLOSURE.csv',joint)
annual=[];bykey={};fb=[];bc=[];indicators=[]
for k,g in groups.items():
 cl=k[0];ss={n:sum(r[n] for r in g) for n in ('requiredH','requiredW','hpHeating','hpDhw','boilerHeating','boilerDhw','electricityH','electricityW','hpHeatingRuntime','hpDhwRuntime','boilerRuntime')};he=bounds[cl,'Heating'];we=bounds[cl,'DHW'];eh=ss['electricityH'];ew=ss['electricityW'];a=dict(**dict(zip(keys,k)),commonCalendar=all(r['commonCalendar'] for r in g),**ss,max_hp_duty=max(r['peakHpDuty'] for r in g),max_modulation=max(r['maximumModulation'] for r in g),heating_electricity_pass=he[0]<=eh<=he[1],dhw_electricity_pass=we[0]<=ew<=we[1],f0_H_min=.30*eh/he[1],f0_H_max=.30*eh/he[0],f0_W_min=.30*ew/we[1],f0_W_max=.30*ew/we[0],literal_pre_hp_residual=sum(r['weights']['literalPreHpCoverageResidual'] for r in g),literal_post_hp_residual=sum(r['weights']['literalPostHpCoverageResidual'] for r in g),max_inclusive_weight_ratio=max(r['weights']['literalBothInclusiveRatio'] for r in g),sourceClosed=False);annual.append(a);bykey[k]=a
for k,a in bykey.items():
 if k[0]!='reference':continue
 sk=('site','site','site')+k[3:]
 if sk not in bykey:continue
 b=bykey[sk];lo=max(a['f0_H_min'],a['f0_W_min'],b['f0_H_min'],b['f0_W_min']);hi=min(a['f0_H_max'],a['f0_W_max'],b['f0_H_max'],b['f0_W_max']);fb.append(dict(**dict(zip(keys,k)),RK_DHW_electricity=a['electricityW'],SK_DHW_electricity=b['electricityW'],common_f0_min=lo,common_f0_max=hi,continuous_intersection=lo<=hi,registered_intersection=any(lo<=v<=hi for v in (.30,.36,.38,.42))))
for k,g in bgroups.items():
 a=bykey[k[:-1]];cl=k[0];eh=a['electricityH'];ew=a['electricityW'];wh=sum(r['boiler']['woodHeating'] for r in g);ww=sum(r['boiler']['woodDhw'] for r in g);ah=sum(r['heatingAuxFrozen'] for r in g);aw=sum(r['dhwAuxFrozen'] for r in g);passed=0
 for service,e,w in [('Heating',eh,wh),('DHW',ew,ww),('Heating_aux',ah,0),('DHW_aux',aw,0)]:
  y=F@np.array([e,w])/192;delta=max(abs(y-refs[cl,service]));match=bool(delta<=.005000001);passed+=match;indicators.append(dict(**dict(zip(keys,k[:-1])),policy=k[-1],service=service,electricity=e,wood=w,PEB_total=y[0],PEB_nonrenewable=y[1],PEB_renewable=y[2],CO2eq=y[3],all_four_indicator_pass=match,max_indicator_delta=delta))
 total=sum(r['heb'] for r in g);ck('annual_carrier_conservation',total,eh+ew+wh+ww+ah+aw);ref=19.39 if cl=='reference' else 30.51
 # monthly oracle from immutable B11L verified Table48 receipt, never used forward
 refrows=[r for r in csv.DictReader((prior/'B11L_T48_MONTHLY.csv').open()) if r['frequency_policy']=='mixed' and r['climate']==cl];errs=[abs(r['heb']-float(refrows[r['month']-1]['printed_HEB'])) for r in g]
 bc.append(dict(**dict(zip(keys,k[:-1])),policy=k[-1],electricityH=eh,electricityW=ew,woodH=wh,woodW=ww,auxH=ah,auxW=aw,HEB=total,HEB_specific=total/192,printed_HEB=ref,annual_delta=total/192-ref,monthly_matches=sum(x<=.0050001 for x in errs),max_monthly_error=max(errs),service_indicator_groups_pass=passed,sourceClosed=False))
# Source-site-only DHW invariance across climates in the investigated fixed modulation branch.
inv=[]
for owner in ('HeatPump','AdditionalGenerator'):
 for wp in ('HeatPumpOnly','AlternativeDaily','AlternativeHourly'):
  kr=('reference','site','site','RoundedClassNormalized',owner,wp);ks=('site','site','site','RoundedClassNormalized',owner,wp);a,b=bykey[kr],bykey[ks];ck('site_DHW_equal_required',a['requiredW'],b['requiredW']);ck('site_DHW_equal_electricity',a['electricityW'],b['electricityW']);ck('site_DHW_equal_boiler_heat',a['boilerDhw'],b['boilerDhw']);ck('site_modulation_floor_RK',a['max_modulation'],.5);ck('site_modulation_floor_SK',b['max_modulation'],.5);assert bounds['reference','DHW'][0]>bounds['site','DHW'][1];inv.append(dict(owner=owner,dhwPolicy=wp,RK_electricity=a['electricityW'],SK_electricity=b['electricityW'],RK_boiler_heat=a['boilerDhw'],SK_boiler_heat=b['boilerDhw'],reference_intervals_disjoint=True))
write('B11M_INTERVAL_RUNTIME.csv',intervalrows);write('B11M_WEIGHT_MONTHLY.csv',monthly);write('B11M_DISPATCH_ANNUAL.csv',annual);write('B11M_COMMON_F0_FEASIBILITY.csv',fb);write('B11M_BOILER_ANNUAL.csv',bc);write('B11M_SERVICE_INDICATORS.csv',indicators);write('B11M_CARRIER_INTERVALS.csv',boundsrows);write('B11M_DHW_INVARIANCE.csv',inv)
summary=dict(dispatch_attempted=len(groups)+len(reject),dispatch_annual=len(groups),dispatch_rejected=len(reject),dispatch_monthly=len(raw),boiler_annual=len(bgroups),boiler_monthly=len(bs),mixed_calendar_annual=sum(not a['commonCalendar'] for a in annual),common_calendar_annual=sum(a['commonCalendar'] for a in annual),independent_checks=sum(checks.values()),max_arithmetic_error=maxerr,check_counts=dict(checks),heating_electricity_matches=sum(a['heating_electricity_pass'] for a in annual),dhw_electricity_matches=sum(a['dhw_electricity_pass'] for a in annual),both_electricity_matches=sum(a['heating_electricity_pass'] and a['dhw_electricity_pass'] for a in annual),common_f0_pairs=len(fb),common_f0_continuous=sum(a['continuous_intersection'] for a in fb),common_f0_registered=sum(a['registered_intersection'] for a in fb),site_dhw_invariance_cases=len(inv),interval_runtime_receipts=len(intervalrows),interval_daily_undefined=sum(x['ratio_daily'] is None for x in intervalrows),interval_hourly_undefined=sum(x['ratio_hourly'] is None for x in intervalrows),interval_daily_over_one=sum(x['ratio_daily'] is not None and x['ratio_daily']>1+1e-10 for x in intervalrows),interval_hourly_over_one=sum(x['ratio_hourly'] is not None and x['ratio_hourly']>1+1e-10 for x in intervalrows),max_projected_hourly_ratio=max(x['ratio_hourly'] for x in intervalrows if x['ratio_hourly'] is not None),annual_heb_matches=sum(abs(a['annual_delta'])<=.0050001 for a in bc),monthly_heb_matches=sum(a['monthly_matches']==12 for a in bc),all_service_indicator_matches=sum(a['service_indicator_groups_pass']==4 for a in bc),max_hp_duty=max(a['max_hp_duty'] for a in annual),max_raw_normalization_error=max(abs(r['weights']['literalExclusiveRatio']-1) for r in raw if r['heatingDays']>0),max_inclusive_weight_ratio=max(r['weights']['literalBothInclusiveRatio'] for r in raw),max_cumulative_weight_ratio=max(r['weights']['literalCumulativeHpRatio'] for r in raw),statutory_admission='HOLD')
(ev/'B11M_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
