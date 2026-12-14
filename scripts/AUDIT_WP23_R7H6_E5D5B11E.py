#!/usr/bin/env python3
"""Independent cross-class allocation and LP capacity bounds; no oracle inputs to solver."""
import collections as C,csv,json,math,sys
from pathlib import Path
import numpy as np
from scipy.optimize import linprog
from scipy.sparse import lil_matrix

ev,parent=map(Path,sys.argv[1:]); checks=[];months=[];cells=[];annual=[]
def load(p): return json.loads(p.read_text())
def csvread(p): return list(csv.DictReader(p.open()))
def write(name,rows):
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def ck(group,case,quantity,actual,expected,tol=1e-8):
 err=abs(actual-expected);checks.append(dict(group=group,case=case,quantity=quantity,actual=actual,expected=expected,abs_error=err,tolerance=tol));assert err<=tol,(group,case,quantity,actual,expected)
def at(x,i):return list(x.values())[i]
def b(v):return math.floor(v+.5) if v>=0 else math.ceil(v-.5)
for mode in ('default','selected'):
 assert csvread(ev/mode/'H5056_2_MONTHLY_1356.csv')==csvread(parent/mode/'H5056_2_MONTHLY_1356.csv')
 rr=csvread(ev/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv');assert len(rr)==113 and sum(bool(r['actual_annual_specific']) for r in rr)==98 and sum(r['monthly_pass']=='True' for r in rr)==(64 if mode=='selected' else 0)
assert csvread(ev/'capacity-control/B11D_T46_REFERENCE_MONTHLY_12.csv')==csvread(parent/'capacity-control/B11D_T46_REFERENCE_MONTHLY_12.csv')
assert csvread(ev/'reference/B11D_T46_REFERENCE_1.csv')[0]['execution_state']=='BLOCKED_OR_EXCEPTION'
assert 'dailyHeatingHours=216; hourlyIntervalHours=38; nominal=12' in (ev/'reference.log').read_text()
p=load(ev/'cross-class/maximum-reference-trace.json')[0]['data']['b11D'];z=p['heating']['zones'][0];L=z['ledger'];d=z['dhwLosses'];a=z['auxiliaryEnergy'];f=z['finalBalance'];
assert p['mode']=='b11e-air-water-cross-class' and p['combinedPowerKw']==12 and not p['statutoryAdmission'] and not p['scenario']['isComplete'] and not d['sourceClosed'] and not a['sourceClosed']
assert z['generatorClassification']['generatorTypeId']=='OIB_AIR_WATER_REFERENCE' and not z['completeHeatingEnergyDemandCalculated']
rr=csvread(ev/'cross-class/B11D_T46_REFERENCE_1.csv')[0];assert rr['classification']=='SOURCE_GAP' and rr['production_execution_allowed']=='false'
assert all('B11E validation-only OIB air/water' in q['sourceId'] and 'source-open' in q['sourceId'] for q in p['carrierLedger']['flows'] if q['use'] in (0,1,2))
base=load(ev/'capacity-control/maximum-reference-trace.json')[0]['data']['b11D'];br=base['heating']['zones'][0]['referenceHeatPumpIntervals'];stand=load(ev/'B11E_STANDALONE.json');assert not stand['statutoryAdmission'] and stand['tests']==1519
N=[31,28,31,30,31,30,31,31,30,31,30,31];RK=[.47,2.73,6.81,11.62,16.2,19.33,21.12,20.56,17.03,11.64,6.16,2.19];AD=[7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8];AM=[3.2,6.3,6.7,6.1,6.4,5.8,6.1,6,6.6,5.4,4.8,3.8];BF=153.6;BGF=192
A=np.zeros((12,12));rhs=np.zeros(12)
for i,n in enumerate(N):A[i,i]=n-15;A[i,(i+1)%12]=15;rhs[i]=RK[(i+1)%12]-RK[i]
slope=np.linalg.solve(A,rhs)
def cap(s,k):return 1-.00318*(s-35)+.0233*(k-7)
def drive(q,s,k,pl):return q/(.36*(273.15+s)/(s-k)*pl) if q else 0.
expected=csvread(ev/'cross-class/B11D_T46_REFERENCE_MONTHLY_12.csv');runtime_cells=z['referenceHeatPumpCrossClassCells'];assert len(runtime_cells)==1450
V=max(250,2.5*BF);test=.4+.2*V**.4;conn=.66;storage_factor=test/(24*45)+conn/1000; pump_h=.001*(45+.11*BF);pump_w=.001*(44+.076*BF);charging=.1*(BF*21/36)**.7
for name,actual,value in [('volume',d['storageVolumePerSystemLitres'],V),('standby conditional generic indirect',d['storageDailyStandbyLossPerSystemKilowattHours'],test),('connections',d['storageConnectionLossPerSystemWattsPerKelvin'],conn),('sink',d['storageMeanTemperatureCelsius'],45)]:ck('STORAGE','annual',name,actual,value)
for i,n in enumerate(N):
 m=i+1;tag=str(m);daily=[RK[i]+(j-15)*slope[i]+(AM[i]-abs(14*slope[i]))*math.sin(2*math.pi*j/n) for j in range(1,n+1)];joint=C.Counter((b(t),b(t-AD[i]*math.cos(2*math.pi*h/24))) for t in daily for h in range(1,25));rows=C.Counter();cols=C.Counter()
 for (j,k),v in joint.items():rows[j]+=v;cols[k]+=v
 state=f['serviceBalanceMonths'][i];qH=state['requiredHeating'];qW=state['requiredDhw'];sh=z['heatingDistribution']['months'][i]['flowTemperatureCelsius'];st=45.;hd=state['heatingDays'];assert hd in (0,n)
 hgt=sum(max(0,20-j)*h/24 for j,h in rows.items()) if hd else 0;hh={j:qH*max(0,20-j)*h/24/hgt/cap(sh,j) if hgt else 0 for j,h in rows.items()};ww={k:qW*h/(n*24)/cap(st,k) for k,h in cols.items()};
 col_h={k:sum(v*hh[j]/rows[j] for (j,k0),v in joint.items() if k==k0) for k in cols};minimum=max(max(hh[j]/rows[j] for j in rows),max((col_h[k]+ww[k])/cols[k] for k in cols))
 # Independent continuous transportation LP: minimum nominal rating under flexible (not uniform) class schedule.
 keys=sorted(joint);nr=len(keys);rkeys=sorted(rows);ckeys=sorted(cols);mat=lil_matrix((len(rkeys)+len(ckeys),2*nr+1));ub=lil_matrix((nr,2*nr+1));bounds=[]
 for l,(j,k) in enumerate(keys):mat[rkeys.index(j),l]=1;mat[len(rkeys)+ckeys.index(k),nr+l]=1;ub[l,l]=1;ub[l,nr+l]=1;ub[l,-1]=-joint[(j,k)]
 obj=np.zeros(2*nr+1);obj[-1]=1;lp=linprog(obj,A_ub=ub.tocsr(),b_ub=np.zeros(nr),A_eq=mat.tocsr(),b_eq=[hh[j] for j in rkeys]+[ww[k] for k in ckeys],bounds=(0,None),method='highs');assert lp.success and lp.fun<=minimum+1e-8
 storage=storage_factor*(45-(20+RK[i])/2)*n*24;ck('STORAGE',tag,'monthly loss',at(d['storageLosses'],i),storage);ck('STORAGE',tag,'unconditioned loss',at(d['unconditionedStorageLosses'],i),storage);ck('STORAGE',tag,'conditioned loss',at(d['conditionedStorageLosses'],i),0);ck('STORAGE',tag,'recoverable heat no tank',at(d['recoverableLosses'],i),at(d['conditionedDistributionLosses'],i)+at(d['emissionLosses'],i)+at(d['branchTemperatureChangeLosses'],i))
 aux=a['months'][i];useful=state['usefulDhw'];required=useful+at(d['emissionLosses'],i)+at(d['distributionLosses'],i)+storage-.5*(aux['dhwDistributionAuxiliaryKilowattHours']+aux['dhwHeatExchangerAuxiliaryKilowattHours']);ck('REQUIRED',tag,'Eq143',qW,required);ck('AUX',tag,'charging rating Eq43',aux['dhwChargingPowerKilowatts'],charging);ck('AUX',tag,'charging power and runtime Eq227-228',aux['dhwStorageAuxiliaryKilowattHours'],pump_w*2.5*useful/charging);ck('AUX',tag,'no liquid-source pump',aux['heatPumpAuxiliaryKilowattHours'],0);ck('AUX',tag,'Eq23 period-qualified receipt',aux['dhwPumpRecoveredHeatKilowattHours'],.5*(aux['dhwDistributionAuxiliaryKilowattHours']+aux['dhwStorageAuxiliaryKilowattHours']) if hd else 0);ck('AUX',tag,'Eq22 receipt',aux['heatingPumpRecoveredHeatKilowattHours'],.5*aux['heatingHydronicDistributionAuxiliaryKilowattHours'])
 for rating in (12,24):
  case=f'{m}/{rating}';s=C.defaultdict(float);reference={(c['dailyClass'],c['hourlyClass']):c for c in runtime_cells if c['month']==m} if rating==12 else {};standcells={(c['DailyClass'],c['HourlyClass']):c for c in stand['cells'] if c['rating']==rating and c['month']==m};assert set(standcells)==set(keys) and (rating!=12 or set(reference)==set(keys))
  rtime=C.Counter();wtime=C.Counter();maxocc=0
  for j,k in keys:
   v=joint[j,k];th=v*hh[j]/rows[j]/rating;tw=(v-th)*(ww[k]/rating)/(cols[k]-col_h[k]/rating);occ=(th+tw)/v;assert -1e-12<=occ<=1+1e-12;pl=.974 if occ<.5 else .974+.05*(occ-.5);qh=th*rating*cap(sh,j);qw=tw*rating*cap(st,k);eh=drive(qh,sh,j,pl);ew=drive(qw,st,k,pl);rtime[j]+=th;wtime[k]+=tw;maxocc=max(maxocc,occ)
   quantities={'calendarHours':v,'heatingHours':th,'dhwHours':tw,'occupancy':occ,'partLoad':pl,'heat':qh,'dhw':qw,'heatingDrive':eh,'dhwDrive':ew};key=f'{case}/{j}/{k}'
   for field,val in quantities.items():
    nfield=field[0].upper()+field[1:] if field in ('calendarHours','heatingHours','dhwHours') else field;ck('STANDALONE',key,field,standcells[j,k][nfield],val)
    if rating==12:ck('INTEGRATED',key,field,reference[j,k][field],val)
   for field,val in [('heat',qh),('dhw',qw),('heatingDrive',eh),('dhwDrive',ew),('heatingRuntime',th),('dhwRuntime',tw)]:s[field]+=val
   cells.append(dict(rating=rating,month=m,daily_class=j,hourly_class=k,**quantities))
  for j in rows:ck('MARGINS',case,'daily class '+str(j),rtime[j],hh[j]/rating)
  for k in cols:ck('MARGINS',case,'hourly class '+str(k),wtime[k],ww[k]/rating)
  ck('MARGINS',case,'monthly H',s['heat'],qH);ck('MARGINS',case,'monthly TW',s['dhw'],qW)
  auxH=pump_h*qH/rating;auxW=pump_w*2.5*useful/charging;auxHsync=pump_h*s['heatingRuntime'];auxWsync=pump_w*s['dhwRuntime'];heb=s['heatingDrive']+s['dhwDrive']+auxH+auxW;sm=next(c for c in stand['months'] if c['rating']==rating and c['month']==m);ck('MONTH',case,'uniform minimum rating',sm['minimumUniformRatingKw'],minimum);ck('MONTH',case,'max occupancy',sm['maxCellOccupancy'],maxocc);ck('MONTH',case,'HEB conditional',sm['hebConditional'],heb);ck('MONTH',case,'HEB synchronous',sm['hebSynchronous'],s['heatingDrive']+s['dhwDrive']+auxHsync+auxWsync)
  if rating==12:
   for field,val in [('generationFinalEnergyElectricityHeating',s['heatingDrive']),('generationFinalEnergyElectricityDhw',s['dhwDrive']),('heatPumpEnvironmentalYieldHeating',qH-s['heatingDrive']),('heatPumpEnvironmentalYieldDhw',qW-s['dhwDrive']),('auxiliaryEnergyHeating',auxH),('auxiliaryEnergyDhw',auxW)]:ck('LEDGER',case,field,at(L[field],i),val)
   ck('LEDGER',case,'HEB',at(z['heatingEnergyDemandKilowattHours'],i),heb);ck('LEDGER',case,'HEB oracle comparison receipt',float(expected[i]['actual_heb_kwh']),heb)
   flow={q['use']:at(q['energyKilowattHours'],i) for q in p['carrierLedger']['flows']};assert all(q['carrier']==5 for q in p['carrierLedger']['flows']);hhsp=BGF*13.890075*n/365
   for k,v in [(0,s['heatingDrive']),(1,s['dhwDrive']),(2,auxH+auxW),(7,hhsp)]:ck('CARRIER',case,str(k),flow[k],v)
   ck('CARRIER',case,'EEB',at(p['scenario']['finalEnergyDemand'],i),heb+hhsp)
  months.append(dict(rating=rating,month=m,calendar_hours=n*24,minimum_uniform_kw=minimum,minimum_flexible_lp_kw=lp.fun,max_cell_occupancy=maxocc,**s,environment_heating=qH-s['heatingDrive'],environment_dhw=qW-s['dhwDrive'],storage_loss=storage,aux_heating_default=auxH,aux_dhw_default=auxW,aux_heating_synchronous=auxHsync,aux_dhw_synchronous=auxWsync,heb=heb,heb_synchronous=s['heatingDrive']+s['dhwDrive']+auxHsync+auxWsync,published_heb=float(expected[i]['expected_heb_kwh']),delta=heb-float(expected[i]['expected_heb_kwh'])))
for rating in (12,24):
 rr=[r for r in months if r['rating']==rating];s={k:sum(r[k] for r in rr) for k in rr[0] if k not in ('rating','month','minimum_uniform_kw','minimum_flexible_lp_kw','max_cell_occupancy')};annual.append(dict(rating=rating,minimum_uniform_kw=max(r['minimum_uniform_kw'] for r in rr),minimum_flexible_lp_kw=max(r['minimum_flexible_lp_kw'] for r in rr),max_cell_occupancy=max(r['max_cell_occupancy'] for r in rr),**s,heb_specific=s['heb']/BGF,heb_synchronous_specific=s['heb_synchronous']/BGF,monthly_print_matches=sum(abs(r['delta'])<=.005 for r in rr)))
for name,records in [('B11E_CHECKS.csv',checks),('B11E_MONTHLY.csv',months),('B11E_CELLS.csv',cells),('B11E_ANNUAL.csv',annual)]:write(name,records)
summary=dict(independent_checks=len(checks),groups=dict(C.Counter(x['group'] for x in checks)),max_arithmetic_error=max(x['abs_error'] for x in checks),standalone_compiled_checks=stand['tests'],integrated_cells=len(runtime_cells),independent_cell_rating_states=len(cells),annual=annual,unchanged_parent_monthly_records=2712,unchanged_parent_capacity_control_months=12,executed=98,historical_matches=64,new_strict_cases=0,statutory_admission='HOLD')
(ev/'B11E_VERIFICATION_SUMMARY.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
