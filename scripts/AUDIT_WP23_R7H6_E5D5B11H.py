#!/usr/bin/env python3
"""Independent diagnostic replay. Forward arithmetic consumes compiled thermal-state receipts, never reference outputs.
H5050 immutable published rows are consumed only after forward replay for carrier/service comparison.
"""
import collections as C, csv, json, math, sys
from pathlib import Path
import numpy as np
from scipy.optimize import linprog
root, ev = map(Path, sys.argv[1:]); raw=json.loads((ev/'B11H_RECEIPTS.json').read_text()); N=[31,28,31,30,31,30,31,31,30,31,30,31]; AD=[7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8]; AM=[3.2,6.3,6.7,6.1,6.4,5.8,6.1,6,6.6,5.4,4.8,3.8]
checks=C.Counter(); max_error=0.; grouped=C.defaultdict(list); forward={}; states={}
def ck(k,a,b,tol=1e-8):
 global max_error
 e=abs(a-b);assert math.isfinite(e) and e<=tol,(k,a,b,e);checks[k]+=1;max_error=max(max_error,e)
def rnd(x):return math.floor(x+.5) if x>=0 else math.ceil(x-.5)
def write(name,rows):
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
for mode in ('hp-buffer','boiler-buffer'):
 traces=json.loads((ev/f'baseline-{mode}'/'service-balance-trace.json').read_text()); baseline=list(csv.DictReader((ev/f'baseline-{mode}'/'H5056_2_MONTHLY_1356.csv').open())); assert len(traces)==2
 for trace in traces:
  id=trace['id'];p=trace['data'];z=p['zone'];S=z['finalBalance']['serviceBalanceMonths'];D=z['heatingDistribution']['months'];AUX=z['auxiliaryEnergy']['months'];T=p['outdoor'];assert not p['statutoryAdmission']
  A=np.zeros((12,12));rhs=np.zeros(12)
  for i,n in enumerate(N):A[i,i]=n-15;A[i,(i+1)%12]=15;rhs[i]=T[(i+1)%12]-T[i]
  slope=np.linalg.solve(A,rhs)
  for owner in ('HeatPump','AdditionalGenerator'):
   data=[]
   for i,n in enumerate(N):
    s=S[i];d=D[i];hd=s['heatingDays'];h=s['requiredHeating'];w=s['requiredDhw'];sink=d['flowTemperatureCelsius'];sink=40 if sink is None else sink;mean=d['meanHeatingCircuitTemperatureCelsius'];days=[T[i]+(j-15)*slope[i]+(AM[i]-abs(14*slope[i]))*math.sin(2*math.pi*j/n) for j in range(1,n+1)];cal=C.Counter((rnd(t),rnd(t-AD[i]*math.cos(2*math.pi*k/24))) for t in days for k in range(1,25));rows=C.Counter();cols=C.Counter()
    for (j,k),v in cal.items():rows[j]+=v;cols[k]+=v
    registered={(x['dailyClass'],x['hourlyClass']):x['calendarHours'] for x in z['bivalentJointCells'] if x['month']==i+1};assert cal==registered;checks['calendar_cells']+=len(cal)
    ishp=lambda j:j>-2 or (j==-2 and owner=='HeatPump')
    hgt={j:max(0,20-j)*v*hd/(24*n) for j,v in rows.items()};tot=sum(hgt.values());share=sum(v for j,v in hgt.items() if ishp(j))/tot if tot else 0
    cap=lambda s,t:8*(1-.00318*(s-35)+.0233*(t-7))
    hocc={j:h*hgt[j]/tot/cap(sink,j)/v if tot and ishp(j) and hgt[j] else 0 for j,v in rows.items()};wh={k:w*v/(24*n)/cap(45,k) for k,v in cols.items()};ch=C.Counter()
    for (j,k),v in cal.items():ch[k]+=v*hocc[j]
    QH=QW=EH=EW=RH=RW=0;peak=0
    for (j,k),v in cal.items():
     heq=v*hocc[j];weq=(v-heq)*wh[k]/(cols[k]-ch[k]);f=heq+weq;mg=max(.5,f/v) if f else 1;fm=1+.2*(1-mg);rh=heq/mg;rw=weq/mg;fc=(rh+rw)/v;pl=.838 if fc<.5 else .177+.02*25-.02*fc*(25-41.1);qh=heq*cap(sink,j) if heq else 0;qw=weq*cap(45,k) if weq else 0;eh=qh/(.30*(273.15+sink)/(sink-j)*pl*fm) if qh else 0;ew=qw/(.30*(273.15+45)/(45-k)*pl*fm) if qw else 0
     assert fc<=1+1e-10;QH+=qh;QW+=qw;EH+=eh;EW+=ew;RH+=rh;RW+=rw;peak=max(peak,fc)
    ck('independent_hp_partition',QH,h*share);ck('independent_dhw_heat',QW,w);cold=sum(v for (j,k),v in cal.items() if not ishp(j)) if hd else 0
    data.append(dict(calendarHours=n*24,heatingHours=hd*24,alternativeClassHours=cold,requiredHeatingHeat=h,requiredDhwHeat=w,boilerUsefulHeatingHeat=max(0,h-QH),meanHeatingCircuitTemperature=mean,hpHeating=QH,hpDhw=QW,hpElectricHeating=EH,hpElectricDhw=EW,hpHeatingRuntime=RH,hpDhwRuntime=RW,peakDuty=peak))
   forward[mode,id,owner]=data
  states[mode,id]=(S,AUX,baseline)
for r in raw:
 mode,id,owner,ownership,connected,pump,i=(r[k] for k in ('mode','id','owner','ownership','connectedBufferLitres','pumpPolicy','month'));m=forward[mode,id,owner][i-1];data=forward[mode,id,owner];S,AUX,baseline=states[mode,id];a=AUX[i-1]
 for k,v in m.items():ck('hp_calendar_and_service_'+k,r[k],v)
 assert not r['sourceClosed'] and not r['boiler']['sourceClosed'];combined=ownership.startswith('Legacy') or ownership.startswith('Combined');cold=ownership=='AlternativeClassOnly';active=lambda x:x['alternativeClassHours'] if cold else x['heatingHours'];available=m['calendarHours'] if combined else active(m);qh=m['boilerUsefulHeatingHeat'];runtime=qh/8;standby=available-runtime;assert standby>=-1e-8;standby=max(0,standby);w=m['requiredDhwHeat'];hb=m['requiredHeatingHeat'] if ownership=='CombinedPlantServiceShare' else qh;frac=w/(hb+w) if hb+w else 0;mean=m['meanHeatingCircuitTemperature'];temp=max(40,mean+(45-mean)*frac) if combined else max(40,mean);bridge=connected*7*60/(8*860);factor=min(.5,150/(1.25*r['bf'])**.9*(1 if bridge<=5 else max(0,(15-bridge)/10)));annual_days=sum(active(x) for x in data)/24;annual_heat=sum(x['boilerUsefulHeatingHeat'] for x in data);cyc=(.6 if combined else 1)*.5*.7*factor*active(m)/24/annual_days*annual_heat if annual_days else 0;standloss=8*.04*(temp-20)/50*standby;op=(1.08/.73-1)*qh;loss=standloss+op+cyc;hl=loss*(1-frac) if combined else loss;wl=loss*frac if combined else 0
 for k,v in dict(availableHours=available,runtimeHours=runtime,standbyHours=standby,meanBoilerTemperature=temp,standbyLoss=standloss,operatingLoss=op,cyclingLoss=cyc,heatingLoss=hl,dhwLoss=wl,woodHeating=qh+hl,woodDhw=wl,storageBridgeMinutes=bridge).items():ck('boiler_'+k,r['boiler'][k],v)
 ph=a['heatingPumpPowerKilowatts'];pc=.001*(44+.076*r['bf']);rh=a['heatingRuntimeHours'];rs=a['heatingStorageAuxiliaryKilowattHours']/pc;rw=a['dhwStorageAuxiliaryKilowattHours']/pc;actual=m['hpHeatingRuntime']+runtime;actualw=m['hpDhwRuntime'];hyd={'ActualGeneratorRuntime':actual,'HeatingSeasonHydronicActualCharging':m['heatingHours'],'DeclaredNominalEquivalentRuntime':m['requiredHeatingHeat']/8}.get(pump,rh);store=rs if pump in ('LegacyEquivalentRuntime','DeclaredDhwRatingEq228') else m['requiredHeatingHeat']/8 if pump=='DeclaredNominalEquivalentRuntime' else actual;dhw=rw if pump=='LegacyEquivalentRuntime' else S[i-1]['usefulDhw']/8 if pump=='DeclaredNominalEquivalentRuntime' else 2.5*S[i-1]['usefulDhw']/8 if pump=='DeclaredDhwRatingEq228' else actualw;ah=a['heatingTotalAuxiliaryKilowattHours']-a['heatingHydronicDistributionAuxiliaryKilowattHours']-a['heatingStorageAuxiliaryKilowattHours']+ph*hyd+pc*store;aw=a['dhwTotalAuxiliaryKilowattHours']-a['dhwStorageAuxiliaryKilowattHours']+pc*dhw;heb=m['hpElectricHeating']+m['hpElectricDhw']+qh+hl+wl+ah+aw
 for k,v in dict(hydronicPower=ph,chargePower=pc,hydHours=hyd,storeHours=store,dhwHours=dhw,heatingAux=ah,dhwAux=aw,heb=heb).items():ck('pump_and_HEB_'+k,r[k],v)
 if owner=='HeatPump' and ownership=='LegacyCombinedBackupShare' and pump=='LegacyEquivalentRuntime':
  original=next(x for x in baseline if x['id']==id and int(x['month'])==i);ck('parent_HEB',r['heb'],float(original['actual_heb_kwh']))
 grouped[mode,id,owner,ownership,connected,pump].append(r)
# Source oracle: independently read the immutable registered rows, not B11G hard-coded copies.
oracle=json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').read_text());rs=next(x for x in oracle['resultSets'] if x['tables']['reference']['tableNumber']==112);assert rs['combination']=='33' and rs['tables']['site']['tableNumber']==113
F=np.array([[1.43,1.13],[.43,.10],[1,1.03],[.074,.009]]); cols={'Heating':'HEB_RH','DHW':'HEB_TW','Heating_aux':'HEB_RH_HE','DHW_aux':'HEB_TW_HE'};indicator_keys=['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'];bounds={};refs={};boundsrows=[]
for cl in ('reference','site'):
 for service,col in cols.items():
  r=np.array([rs['tables'][cl]['rows'][k][col] for k in indicator_keys]);refs[cl,service]=r;A=np.vstack([F,-F]);b=np.r_[r+.005,-r+.005];bs=[(0,None),(0,0) if service.endswith('aux') else (0,None)];out=[]
  for c in ([1,0],[0,1],[1,1]):
   lo=linprog(c,A_ub=A,b_ub=b,bounds=bs,method='highs');hi=linprog(-np.array(c),A_ub=A,b_ub=b,bounds=bs,method='highs');assert lo.success and hi.success;out.extend([lo.fun*192,-hi.fun*192])
  bounds[cl,service]=out;boundsrows.append(dict(climate=cl,service=service,electricity_min=out[0],electricity_max=out[1],wood_min=out[2],wood_max=out[3],total_min=out[4],total_max=out[5]))
annual=[];service_results=[]
for (mode,id,owner,ownership,connected,pump),g in grouped.items():
 assert len(g)==12 and sorted(x['month'] for x in g)==list(range(1,13));cl='reference' if id.endswith('REAL_REFERENCE') else 'site';S,AUX,baseline=states[mode,id];base={int(x['month']):float(x['expected_heb_kwh']) for x in baseline if x['id']==id};target=19.39 if cl=='reference' else 30.51
 common=dict(mode=mode,id=id,owner=owner,ownership=ownership,connectedBufferLitres=connected,pumpPolicy=pump);sumk=lambda k:sum(x[k] for x in g);sumb=lambda k:sum(x['boiler'][k] for x in g);eh,ew,wh,ww,ah,aw=[sumk('hpElectricHeating'),sumk('hpElectricDhw'),sumb('woodHeating'),sumb('woodDhw'),sumk('heatingAux'),sumk('dhwAux')];total=sumk('heb');pass_count=0;joint_count=0
 for service,e,w in [('Heating',eh,wh),('DHW',ew,ww),('Heating_aux',ah,0),('DHW_aux',aw,0)]:
  elo,ehi,wlo,whi,tlo,thi=bounds[cl,service];ind=F@np.array([e,w])/192;delta=ind-refs[cl,service];joint=bool(np.all(np.abs(delta)<=.005+1e-9));pair=elo-1e-8<=e<=ehi+1e-8 and wlo-1e-8<=w<=whi+1e-8;pass_count+=pair;joint_count+=joint;service_results.append(dict(**common,service=service,electricity=e,wood=w,electricity_min=elo,electricity_max=ehi,wood_min=wlo,wood_max=whi,carrier_pair_pass=pair,all_four_indicator_pass=joint,max_indicator_delta=float(max(abs(delta)))))
 annual.append(dict(**common,hp_heating_heat=sumk('hpHeating'),boiler_useful_heating=sumk('boilerUsefulHeatingHeat'),hp_dhw_heat=sumk('hpDhw'),electricity_H=eh,electricity_DHW=ew,wood_H=wh,wood_DHW=ww,standby_loss=sumb('standbyLoss'),operating_loss=sumb('operatingLoss'),cycling_loss=sumb('cyclingLoss'),boiler_available_hours=sumb('availableHours'),boiler_runtime=sumb('runtimeHours'),HP_runtime_H=sumk('hpHeatingRuntime'),HP_runtime_DHW=sumk('hpDhwRuntime'),hydronic_runtime=sumk('hydHours'),heating_charge_runtime=sumk('storeHours'),DHW_charge_runtime=sumk('dhwHours'),aux_H=ah,aux_DHW=aw,HEB=total,HEB_specific=total/192,target_annual=target,annual_delta=total/192-target,monthly_matches=sum(abs(x['heb']-base[x['month']])<=.011 for x in g),max_monthly_abs_error=max(abs(x['heb']-base[x['month']]) for x in g),carrier_pairs_pass=pass_count,full_service_indicator_matches=joint_count,source_closed=False))
# Compiled candidate: verify every ledger row, native H5050 component, and actual monthly HEB.
rated=[]; f0bounds=[]
for mode in ('hp-buffer','boiler-buffer'):
 parents=json.loads((ev/f'baseline-{mode}'/'service-balance-trace.json').read_text()); candidates=json.loads((ev/f'{mode}-rated-dhw'/'service-balance-trace.json').read_text()); actualrows=list(csv.DictReader((ev/f'{mode}-rated-dhw'/'H5056_2_MONTHLY_1356.csv').open()));assert len(candidates)==2
 for tr in candidates:
  id=tr['id'];cl='reference' if id.endswith('REAL_REFERENCE') else 'site';p=tr['data'];z=p['zone'];base=next(t for t in parents if t['id']==id)['data'];bz=base['zone']; assert not p['statutoryAdmission'] and not z['completeHeatingEnergyDemandCalculated'] and not z['validationCaseNumericallyAccepted']
  g=grouped[mode,id,'HeatPump','LegacyCombinedBackupShare',0,'DeclaredDhwRatingEq228'];g={r['month']:r for r in g};annual_aux=0;parent_aux=0;monthlyerrors=[]
  for i in range(12):
   m=i+1;r=g[m];a=z['auxiliaryEnergy']['months'][i];ba=bz['auxiliaryEnergy']['months'][i];ck('rated_declared_power',a['dhwChargingPowerKilowatts'],8);ck('rated_auxiliary',a['dhwTotalAuxiliaryKilowattHours'],r['dhwAux']);ck('rated_heating_auxiliary',a['heatingTotalAuxiliaryKilowattHours'],r['heatingAux']);annual_aux+=a['dhwTotalAuxiliaryKilowattHours'];parent_aux+=ba['dhwTotalAuxiliaryKilowattHours']
   for k,v in z['ledger'].items():
    if isinstance(v,dict) and len(v)==12 and all(isinstance(t,(int,float)) for t in v.values()):
     ck('rated_ledger_'+k,list(v.values())[i],r['dhwAux'] if k=='auxiliaryEnergyDhw' else list(bz['ledger'][k].values())[i])
   # H5050 retains combined auxiliary parent row and non-additive DHW/heating provenance.
   flows=p['flows'];ck('rated_HEB_flow_sum',sum(f['energy'][i] for f in flows),r['heb']);af=next(f for f in flows if f['use']=='HeatingAuxiliary');components=af['auxiliaryComponents'];ck('rated_H5050_native_DHW',sum(c['energy'][i] for c in components if c['sourceComponentPath'].split('/')[-1].startswith('DHW_')),r['dhwAux']);ck('rated_H5050_native_H',sum(c['energy'][i] for c in components if not c['sourceComponentPath'].split('/')[-1].startswith('DHW_')),r['heatingAux']);ck('rated_H5050_native_total',sum(c['energy'][i] for c in components),af['energy'][i])
   for use,carrier,value in [('SpaceHeating','Electricity',r['hpElectricHeating']),('DomesticHotWater','Electricity',r['hpElectricDhw']),('SpaceHeating','SolidBiogenic',r['boiler']['woodHeating']),('DomesticHotWater','SolidBiogenic',r['boiler']['woodDhw'])]:ck('rated_H5050_carrier_'+use+'_'+carrier,sum(f['energy'][i] for f in flows if f['use']==use and f['carrier']==carrier),value)
   row=next(x for x in actualrows if x['id']==id and int(x['month'])==m);ck('rated_compiled_HEB',float(row['actual_heb_kwh']),r['heb']);monthlyerrors.append(abs(float(row['actual_heb_kwh'])-float(row['expected_heb_kwh'])))
  elo,ehi,*_=bounds[cl,'DHW_aux']; assert elo<=annual_aux<=ehi;ind=F@np.array([annual_aux,0])/192; assert np.all(abs(ind-refs[cl,'DHW_aux'])<=.005+1e-9)
  rated.append(dict(mode=mode,id=id,legacy_rating=bz['auxiliaryEnergy']['months'][0]['dhwChargingPowerKilowatts'],declared_rating=8,legacy_dhw_aux=parent_aux,declared_dhw_aux=annual_aux,reference_min=elo,reference_max=ehi,all_four_H5050_aux_indicators_pass=True,HEB_specific=sum(r['heb'] for r in g.values())/192,max_monthly_abs_error=max(monthlyerrors),statutory_admission=False))
  if mode=='hp-buffer':
   e=sum(r['hpElectricDhw'] for r in g.values());lo,hi,*_=bounds[cl,'DHW'];f0bounds.append(dict(climate=cl,all_hp_DHW_electricity_at_f0_030=e,required_f0_min=.30*e/hi,required_f0_max=.30*e/lo,source_closed=False))
assert f0bounds[0]['required_f0_max']<f0bounds[1]['required_f0_min']
write('B11H_RATED_DHW_COMPILED.csv',rated);write('B11H_DHW_F0_DIAGNOSTIC.csv',f0bounds)
write('B11H_ANNUAL.csv',annual);write('B11H_CARRIER_INTERVALS.csv',boundsrows);write('B11H_SERVICE_INDICATORS.csv',service_results)
summary=dict(monthly_receipts=len(raw),annual_hypotheses=len(annual),independent_checks=sum(checks.values()),max_error=max_error,check_counts=dict(checks),parent_monthly_checks=checks['parent_HEB'],rated_dhw_compiled_months=checks['rated_compiled_HEB'],rated_dhw_auxiliary_matches=len(rated),rated_dhw_auxiliary_total=len(rated),fully_matched_annual=sum(abs(r['annual_delta'])<=.005 for r in annual),fully_matched_monthly=sum(r['monthly_matches']==12 for r in annual),all_service_carrier_matches=sum(r['carrier_pairs_pass']==4 for r in annual),all_service_indicator_matches=sum(r['full_service_indicator_matches']==4 for r in annual),strict_admission='HOLD');(ev/'B11H_SUMMARY.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
